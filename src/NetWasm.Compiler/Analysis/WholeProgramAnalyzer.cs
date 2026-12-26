// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;

using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Analysis.Reachability;

namespace NetWasm.Compiler.Analysis;

// Builder for the immutable reachable-program closure. Composition happens in
// WholeProgramAnalyzerFactory; this type owns only one Build action.
internal sealed class ReachabilityClosureBuilder(
    IReachabilitySessionFactory sessions,
    IReachabilityRootSeeder roots,
    IReachabilityQueueDrainer queues,
    IReachabilityDerivedRootExpander derivedRoots,
    IReachableProgramBuilder programBuilder,
    IDelegateTypeRecognizer delegateTypes,
    ITypeTestPlanner typeTestPlanner,
    IModuleInitializerOrderer moduleInitializerOrderer,
    IAnalysisStepRecorder steps,
    ICompilerMemoryReleaser memory,
    ReceiverFlow.IClosureReceiverFlowFactory receiverFlows,
    TypeSwitches.ITypeSwitchFolder typeSwitches,
    TypeSwitches.ITypeObjectProducibilityAnalyzer typeSwitchCheck) : IReachabilityClosureBuilder
{
    private readonly TypeSwitches.ITypeObjectProducibilityAnalyzer _typeSwitchCheck = typeSwitchCheck ??
        throw new ArgumentNullException(nameof(typeSwitchCheck));
    private readonly TypeSwitches.ITypeSwitchFolder _typeSwitches = typeSwitches ??
        throw new ArgumentNullException(nameof(typeSwitches));
    private readonly IReachabilitySessionFactory _sessions = sessions ??
        throw new ArgumentNullException(nameof(sessions));
    private readonly IReachabilityRootSeeder _roots = roots ??
        throw new ArgumentNullException(nameof(roots));
    private readonly IReachabilityQueueDrainer _queues = queues ??
        throw new ArgumentNullException(nameof(queues));
    private readonly IReachabilityDerivedRootExpander _derivedRoots = derivedRoots ??
        throw new ArgumentNullException(nameof(derivedRoots));
    private readonly IReachableProgramBuilder _programBuilder = programBuilder ??
        throw new ArgumentNullException(nameof(programBuilder));
    private readonly IDelegateTypeRecognizer _delegateTypes = delegateTypes ??
        throw new ArgumentNullException(nameof(delegateTypes));
    private readonly ITypeTestPlanner _typeTestPlanner = typeTestPlanner ??
        throw new ArgumentNullException(nameof(typeTestPlanner));
    private readonly IModuleInitializerOrderer _moduleInitializerOrderer = moduleInitializerOrderer ??
        throw new ArgumentNullException(nameof(moduleInitializerOrderer));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));
    private readonly ICompilerMemoryReleaser _memory = memory ?? throw new ArgumentNullException(nameof(memory));
    private readonly ReceiverFlow.IClosureReceiverFlowFactory _receiverFlows =
        receiverFlows ?? throw new ArgumentNullException(nameof(receiverFlows));

    // The closure: the roots are queued, then the queues drain and the derived roots are added until neither adds
    // anything.
    public ReachableProgram Build(
        MethodDefinitionModel? entryPoint,
        IEnumerable<ProgramExport> requestedExports,
        ReachabilityRoots? roots = null,
        ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
    {
        ArgumentNullException.ThrowIfNull(requestedExports);
        roots ??= ReachabilityRoots.Empty;
        var exports = requestedExports.ToArray();
        var outwardBoundaries = exports
            .Select(export => export.Method)
            .ToHashSet();
        if (entryPoint is not null)
        {
            outwardBoundaries.Add(entryPoint.Key);
        }
        var (snapshot, folded, foldedMethods) = Close(entryPoint, exports, roots, outwardBoundaries, rewrittenBodies);
        // The build's ledger and receiver flow are released by now: the program is built from the snapshot alone, so the
        // ledger is not held beside the snapshot's copy of it (nor, through the flow, into the next closure build).
        _memory.Release();
        var program = _steps.Record("program", () => _programBuilder.Build(
            entryPoint,
            [.. exports],
            snapshot,
            _delegateTypes,
            _typeTestPlanner));
        if (!folded.IsEmpty) _steps.Record("type switch check", () => Check(program, folded));
        return program with
        {
            ModuleInitializers = _moduleInitializerOrderer.Order(program.ModuleInitializers),
            ReducedMethods = rewrittenBodies is null ? foldedMethods : foldedMethods.Union(rewrittenBodies.Keys),
        };
    }

    // Every build that folds checks the fold against the finished program: no type whose comparisons it folded can be
    // made by what the program reaches (TypeSwitches.TypeObjectProducibilityAnalyzer). The fold rests on optimization
    // rounds never letting the program make a folded type; a round that broke that would otherwise drop live arms.
    private void Check(ReachableProgram program, ImmutableArray<CliTypeIdentity> folded)
    {
        var producible = _typeSwitchCheck.Producible(program);
        var made = folded.Where(type => producible is null || producible.Contains(type.CanonicalName))
            .Select(static type => type.CanonicalName).ToArray();
        if (made.Length > 0)
        {
            throw new InvalidOperationException(
                $"The type switch fold folded comparisons with {string.Join(", ", made)}, which the finished program can make.");
        }
    }

    // Runs the closure to its fixed point, folds the comparisons with typeof whose type it cannot make, and snapshots its
    // ledger, with each gated call's receiver flow admission; and the types it folded, with the methods it folded them in.
    private (ReachabilityLedgerSnapshot Snapshot, ImmutableArray<CliTypeIdentity> Folded, ImmutableHashSet<string> FoldedMethods) Close(
        MethodDefinitionModel? entryPoint, ProgramExport[] exports,
        ReachabilityRoots roots, HashSet<EntityKey> outwardBoundaries, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies)
    {
        using var session = _sessions.Create(entryPoint, outwardBoundaries, rewrittenBodies);
        // Dispatched calls go by receiver flow (RECEIVER_TYPE_FLOW_DESIGN.md, steps C and D): their candidates
        // wait in the gate, and each quiescence settles the flow and releases what it admits.
        var flow = _receiverFlows.Create(session.State, entryPoint, exports, roots);
        session.DispatchGate = flow.Gate;
        _roots.Seed(session, entryPoint, roots, exports);
        for (var iteration = 1; ; iteration++)
        {
            var before = session.CaptureClosureStamp();
            _steps.Record($"drain {iteration}", () => _queues.Drain(session));
            // The flow settles as soon as a drain leaves nothing pending; what it releases is drained before derived
            // roots run, which cost the same whether or not anything changed.
            if (session.State.Pending.Count == 0 && session.State.PendingDispatches.Count == 0 &&
                _steps.Record($"receiver flow {iteration}", flow.Settle) > 0)
            {
                continue;
            }
            _steps.Record($"derived roots {iteration}", () => _derivedRoots.Expand(session));
            if (session.State.Pending.Count == 0 && session.State.PendingDispatches.Count == 0)
                _steps.Record($"receiver flow {iteration} after roots", flow.Settle);
            // A drain and an expansion allocate far more than they keep (84 GB for an 11 GB ledger on Devolutions'
            // Avalonia sample), and Satori keeps what they freed committed.
            _memory.Release();
            if (session.State.Pending.Count == 0 &&
                session.State.PendingDispatches.Count == 0 &&
                !session.State.TypeSwitches.HasWork(session.TypeFactReads) &&
                session.CaptureClosureStamp() == before)
            {
                break;
            }
        }
        var folded = _steps.Record("type switch fold", () => _typeSwitches.Fold(new(session.State.TypeSwitches,
            session.TypeFactReads, session.State.Methods, session.State.ConstructedMethods, rewrittenBodies)));
        var snapshot = _steps.Record("ledger snapshot", () => ReachabilityLedgerSnapshot.From(session.State));
        return (snapshot with { ReceiverFlowAdmissions = _steps.Record("site admissions", flow.SiteAdmissions) }, folded,
            session.State.TypeSwitches.Folded.ToImmutableHashSet(StringComparer.Ordinal));
    }
}

// Facade for the reachability closure builder used by the compiler pipeline.
internal sealed class WholeProgramAnalyzer(
    IReachabilityClosureBuilder closureBuilder) : IWholeProgramAnalyzer
{
    private readonly IReachabilityClosureBuilder _closureBuilder =
        closureBuilder ?? throw new ArgumentNullException(nameof(closureBuilder));

    public ReachableProgram Analyze(
        MethodDefinitionModel? entryPoint,
        IEnumerable<ProgramExport> requestedExports,
        ReachabilityRoots? roots = null,
        ImmutableDictionary<string, CilMethodBody>? startingBodies = null) =>
        _closureBuilder.Build(entryPoint, requestedExports, roots, startingBodies);
}
