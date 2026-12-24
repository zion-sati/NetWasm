// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis;

// A BeforeFieldInit type may initialize at or before the first access to its static fields (ECMA-335 I.8.9.5), but
// O0 and desktop .NET initialize it at the access, so its initializer's effects and failure come after everything
// before that access. A check moves earlier only where nothing that runs between its new place and the access could
// tell the difference: every path from there reaches an access of the type with no instruction on the way that reads
// or writes memory other than the method's own arguments and locals, calls, allocates, may throw, checks another type
// that has an initializer, leaves the method or goes around a loop. Such a check moves to the method's entry, and the
// static field initialization classifier treats the method's other accesses to that type as initialized; or it moves
// before a loop (LoopCheckPlanner), and the proof of initialized accesses finds the loop's accesses covered. Either way a loop
// over a static field no longer checks, and keeps references in a root frame across that check, on every iteration.
// A method with exception regions keeps its checks where they are, so an initializer that fails still fails inside the
// region that handles it.
// A static method or constructor of a precise type checks its own type at its entry whatever its paths: invoking it
// triggers that type's initializer (ECMA-335 II.10.5.3.1), so its accesses to the type's fields, and those of the
// type's static methods inlined into it, need no checks of their own.
internal sealed class BeforeFieldInitEntryInitializer(
    IControlFlowGraphBuilder graphs,
    IStaticFieldAccessClassifier accesses,
    IStaticFieldOwnerReader owners,
    IEntryStaticAccessReader entries,
    ITypeInitializationReader initializations,
    IOwnTypeTriggerDecider triggers,
    IDepthFirstWalker walks,
    IEntryCheckPlanner entryChecks,
    IFirstStaticAccessFinder firstAccesses,
    ILoopCheckPlanner loopChecks,
    IInitializationCheckWriter checks,
    bool enabled) : IBeforeFieldInitEntryInitializer
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IStaticFieldAccessClassifier _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IStaticFieldOwnerReader _owners = owners ?? throw new ArgumentNullException(nameof(owners));
    private readonly IEntryStaticAccessReader _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly ITypeInitializationReader _initializations = initializations ??
        throw new ArgumentNullException(nameof(initializations));
    private readonly IOwnTypeTriggerDecider _triggers = triggers ?? throw new ArgumentNullException(nameof(triggers));
    private readonly IDepthFirstWalker _walks = walks ?? throw new ArgumentNullException(nameof(walks));
    private readonly IEntryCheckPlanner _entryChecks = entryChecks ?? throw new ArgumentNullException(nameof(entryChecks));
    private readonly IFirstStaticAccessFinder _firstAccesses = firstAccesses ??
        throw new ArgumentNullException(nameof(firstAccesses));
    private readonly ILoopCheckPlanner _loopChecks = loopChecks ?? throw new ArgumentNullException(nameof(loopChecks));
    private readonly IInitializationCheckWriter _checks = checks ?? throw new ArgumentNullException(nameof(checks));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!enabled || !body.ExceptionRegions.IsEmpty || body.Method.Name == ".cctor") return body;
        var state = new EntryInitializationState(_entries.Read(body.Instructions).Select(_owners.Read));
        var candidates = body.Instructions
            .Where(_accesses.Classify)
            .Select(access => (Access: access, Owner: _owners.Read(access)))
            .Where(candidate => !state.Checked.Contains(candidate.Owner.InitializationKey) &&
                (_initializations.Read(candidate.Owner.Type) == TypeInitialization.OnAccess || _triggers.Triggers(body, candidate.Owner)))
            .ToArray();
        if (candidates.Length == 0) return body;

        // The method's own precise type initializes as it is invoked, so its checks go first; then the types whose
        // first access nothing observable precedes, in the order their checks would have run; then the checks that
        // run once before a loop rather than on each iteration.
        var own = candidates.Where(candidate => _triggers.Triggers(body, candidate.Owner))
            .DistinctBy(static candidate => candidate.Owner.InitializationKey).ToArray();
        foreach (var (_, owner) in own) state.Checked.Add(owner.InitializationKey);
        var graph = _graphs.Build(body);
        var walk = _walks.Walk(graph);
        CilInstruction[] entry = [.. own.Select(static candidate => candidate.Access), .. _entryChecks.Plan(graph, walk, state)];
        var loops = _loopChecks.Plan(graph, walk, _firstAccesses.Find(graph, walk, state));
        if (entry.Length == 0 && loops.Count == 0) return body;

        // A branch to the first instruction re-enters the method's body after the entry checks.
        var spliced = RenumberedInstructions.Splice(body,
            [.. body.Instructions.Select(instruction => loops.TryGetValue(instruction.Offset, out var placed) ? placed : [instruction])],
            [.. entry.SelectMany(_checks.Write)]);
        // A check before a loop sits on what the loop's header starts with.
        return spliced with { MaxStack = Math.Max(body.MaxStack + (loops.Count == 0 ? 0 : 1), 1) };
    }
}
