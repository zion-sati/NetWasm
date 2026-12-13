// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeSwitchFolder
{
    // Answers false, in the bodies the finished closure holds, each comparison with a type whose Type object the program
    // cannot make, and erases the code its equal edge guarded; the types it folded.
    ImmutableArray<CliTypeIdentity> Fold(TypeSwitchFoldRequest request);
}

// What a fold reads and writes: the finished closure's comparisons with typeof, the type facts the program reads, the
// bodies it holds (each folded body replaces its source there), and the bodies the reductions rewrote, which this build
// analyzed in place of their sources.
internal sealed record TypeSwitchFoldRequest(
    TypeSwitchLedger Switches,
    RuntimeTypeFactReads Reads,
    IDictionary<EntityKey, ManagedMethodBody> Methods,
    IDictionary<string, ManagedMethodBody> ConstructedMethods,
    ImmutableDictionary<string, CilMethodBody>? RewrittenBodies);

// A comparison whose group never opened (TypeSwitchLedger) is false in every run: one Type object exists per type, and
// nothing in the program makes this one. Its rewrite (TypeComparisonSite.Unequal) and the branch it decides keep every
// instruction's offset, as erasure does, so the facts the closure took from the body's other instructions, its call
// sites and the receiver flow's sites still name them. The groups inside a group that never opened are erased with it.
//
// Each closure build analyzes the methods from their sources, so a later build decides each comparison again; but a
// body a reduction rewrote after a build folded it keeps that build's fold. A later build that can make such a type
// fails the compile: the code its comparison guarded is gone. The work is linear in the folded bodies.
internal sealed class TypeSwitchFolder(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    ITypeSwitchFoldObserver observer) : ITypeSwitchFolder
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly ITypeSwitchFoldObserver _observer = observer ?? throw new ArgumentNullException(nameof(observer));
    // The types each method's body had folded in the last build, the rewritten bodies that build analyzed, and the types
    // whose fold a rewritten body keeps.
    private Dictionary<string, ImmutableArray<CliTypeIdentity>> _lastFolds = new(StringComparer.Ordinal);
    private ImmutableDictionary<string, CilMethodBody>? _lastRewritten;
    private readonly Dictionary<CliTypeIdentity, string> _kept = [];
    private int _builds;

    public ImmutableArray<CliTypeIdentity> Fold(TypeSwitchFoldRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _builds++;
        var switches = request.Switches;
        if (switches.HasWork(request.Reads))
        {
            throw new InvalidOperationException("The closure finished with comparisons with typeof that can still open.");
        }
        Keep(request.RewrittenBodies);
        foreach (var (type, method) in _kept)
        {
            if (switches.CanMake(type))
            {
                throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant,
                    $"A reduction rewrote {method} after a comparison in it with typeof({type.CanonicalName}) was folded, " +
                    $"and the program can now make that type's Type object."));
            }
        }

        var folded = new SortedDictionary<string, CliTypeIdentity>(StringComparer.Ordinal);
        var kept = new HashSet<string>(StringComparer.Ordinal);
        var folds = new Dictionary<string, ImmutableArray<CliTypeIdentity>>(StringComparer.Ordinal);
        var comparisons = 0;
        foreach (var (name, method) in switches.Methods)
        {
            var groups = method.Analysis.TypeSwitchGroups;
            comparisons += groups.Length;
            List<TypeSwitchGroup>? closed = null;
            for (var group = 0; group < groups.Length; group++)
            {
                var type = groups[group].Type;
                if (method.Open[group])
                {
                    kept.Add(type.CanonicalName);
                    continue;
                }
                // A group inside one that never opened goes with it.
                var parent = groups[group].Parent;
                if (parent >= 0 && !method.Open[parent]) continue;
                if (switches.CanMake(type))
                {
                    throw new InvalidOperationException(
                        $"The comparison with typeof({type.CanonicalName}) in {name} never opened, though the program can make the type.");
                }
                (closed ??= []).Add(groups[group]);
                folded.TryAdd(type.CanonicalName, type);
            }
            if (closed is null) continue;
            var body = FoldBody(method.Analysis.Body, closed);
            if (method.Analysis.Method.IsConstructed) request.ConstructedMethods[name] = body;
            else request.Methods[method.Analysis.Method.Definition.Key] = body;
            folds.Add(name, [.. closed.Select(static group => group.Type).Distinct()]);
        }
        _lastFolds = folds;
        kept.ExceptWith(folded.Keys);
        _observer.Observe(new(_builds, comparisons, switches.Methods.Count, folded.Count, kept.Count, switches.Scans,
            folds.Count)
        {
            FoldedTypes = [.. folded.Keys],
            KeptTypes = [.. kept],
        });
        return [.. folded.Values];
    }

    // The bodies the reductions rewrote since the last build from a body that build folded keep its fold.
    private void Keep(ImmutableDictionary<string, CilMethodBody>? rewrittenBodies)
    {
        if (rewrittenBodies is not null)
        {
            foreach (var (name, body) in rewrittenBodies)
            {
                if (_lastRewritten is not null && _lastRewritten.TryGetValue(name, out var earlier) && ReferenceEquals(earlier, body))
                    continue;
                if (!_lastFolds.TryGetValue(name, out var types)) continue;
                foreach (var type in types) _kept.TryAdd(type, name);
            }
        }
        _lastRewritten = rewrittenBodies;
    }

    // The body with each closed comparison answered false and the code it guarded erased, validated again.
    private ManagedMethodBody FoldBody(ManagedMethodBody managed, List<TypeSwitchGroup> closed)
    {
        var source = managed.Body;
        var instructions = source.Instructions.ToBuilder();
        var claimed = new HashSet<int>();
        foreach (var group in closed)
        {
            var site = group.Site;
            for (var position = 0; position < site.Indexes.Length; position++)
            {
                if (!claimed.Add(site.Indexes[position]))
                {
                    throw new InvalidOperationException(
                        $"Two comparisons with typeof in {managed.Method.CanonicalName} rewrite instruction {site.Indexes[position]}.");
                }
                instructions[site.Indexes[position]] = site.Unequal[position];
            }
            Decide(instructions, site);
        }
        var rewritten = Carried(source, source with { Instructions = instructions.MoveToImmutable() });
        var erased = UnreachableCodeEraser.Erase(rewritten, _graphs.Build(rewritten));
        return new ManagedMethodBody(managed.Method, _stacks.Validate(_graphs.Build(erased)));
    }

    // A comparison tested by the brtrue or brfalse after it: the answer it now pushes decides the branch, which becomes a
    // br or goes, with the answer. A beq or bne.un decides itself (TypeComparisonSite.Unequal).
    private static void Decide(ImmutableArray<CilInstruction>.Builder instructions, TypeComparisonSite site)
    {
        var answer = site.Indexes[^1];
        if (site.Branch < 0 || site.Branch == answer) return;
        if (instructions[answer] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } })
        {
            throw new InvalidOperationException(
                $"The comparison with typeof({site.Type.CanonicalName}) tested at index {site.Branch} answers no constant.");
        }
        var branch = instructions[site.Branch];
        var taken = (branch.Operation == CilOperation.BranchIfTrue) == (value != 0);
        instructions[answer] = instructions[answer] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        instructions[site.Branch] = taken
            ? branch with { Operation = CilOperation.Branch }
            : branch with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
    }

    // The proofs speak of the instructions the fold keeps, at the same offsets.
    private static CilMethodBody Carried(CilMethodBody source, CilMethodBody rewritten) => rewritten with
    {
        ArrayBoundsProof = source.ArrayBoundsProof is { } bounds && bounds.Instructions == source.Instructions
            ? bounds with { Instructions = rewritten.Instructions }
            : source.ArrayBoundsProof,
        IntegerCheckProof = source.IntegerCheckProof is { } checks && checks.Instructions == source.Instructions
            ? checks with { Instructions = rewritten.Instructions }
            : source.IntegerCheckProof,
    };
}
