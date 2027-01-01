// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;

namespace NetWasm.Compiler.Analysis;

// A method's optimized body and what it adds to the whole program: the exceptions it can throw, the handlers that can run,
// the instructions' facts, the types the optimization stopped constructing, and the comparisons with typeof(X), each with the
// facts of its typeof and of the code its equal edge guards until X's Type object can exist (TypeSwitchPartition).
internal sealed class ReachableMethodAnalyzer(
    IStartingBodyReader startingBodies,
    IReachableBodyOptimizer optimizer,
    ITypeSwitchPartitioner typeSwitches,
    IGroupedExceptionFinder exceptions,
    IReachabilityInstructionAnalyzer instructionAnalyzer,
    IRemovedConstructionFinder removedConstructions,
    ITypeSwitchFactsBuilder typeSwitchFacts,
    IMethodContributionFingerprinter contributions,
    IMethodItemFingerprinter items) : IReachableMethodAnalyzer
{
    private readonly IStartingBodyReader _startingBodies = startingBodies ?? throw new ArgumentNullException(nameof(startingBodies));
    private readonly IReachableBodyOptimizer _optimizer = optimizer ?? throw new ArgumentNullException(nameof(optimizer));
    private readonly ITypeSwitchPartitioner _typeSwitches = typeSwitches ?? throw new ArgumentNullException(nameof(typeSwitches));
    private readonly IGroupedExceptionFinder _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));
    private readonly IReachabilityInstructionAnalyzer _instructionAnalyzer = instructionAnalyzer ??
        throw new ArgumentNullException(nameof(instructionAnalyzer));
    private readonly IRemovedConstructionFinder _removedConstructions = removedConstructions ??
        throw new ArgumentNullException(nameof(removedConstructions));
    private readonly ITypeSwitchFactsBuilder _typeSwitchFacts = typeSwitchFacts ?? throw new ArgumentNullException(nameof(typeSwitchFacts));
    private readonly IMethodContributionFingerprinter _contributions = contributions ?? throw new ArgumentNullException(nameof(contributions));
    private readonly IMethodItemFingerprinter _items = items ?? throw new ArgumentNullException(nameof(items));

    public ReachableMethodAnalysis Analyze(ReachableMethodRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var starting = _startingBodies.Read(request);
        var bodies = _optimizer.Optimize(request, starting);
        var final = bodies.Final;
        var partition = request.ComparisonsAreDecided ? null : _typeSwitches.Partition(final.ControlFlow.Graph);
        var groupCount = partition?.Groups.Length ?? 0;
        var grouped = _exceptions.Find(final, partition, groupCount);
        var catchTypes = grouped.Regions[0]
            .Where(region => region.CatchType is not null)
            .Select(region => region.CatchType!.Value)
            .ToImmutableArray();
        var instructions = _instructionAnalyzer.Analyze(partition is null
            ? new(request.Method, final.Body)
            : new(request.Method, final.Body) { Groups = partition.Instructions, GroupCount = groupCount });
        var removed = _removedConstructions.Find(request.Method, bodies, instructions);
        var facts = _typeSwitchFacts.Build(final.Body, partition, instructions, grouped, removed);
        var analysis = new ReachableMethodAnalysis(
            request.Method,
            final,
            catchTypes,
            grouped.Requirements[0],
            instructions)
        {
            ReachableRegions = grouped.Regions[0],
            OptimizedAgain = starting.OptimizedAgain,
            RequiredTypes = facts.RequiredTypes,
            TypeSwitchGroups = facts.Groups,
            TypeSwitchOffsets = facts.Offsets,
        };

        // Fingerprinted here, on the worker, rather than as the closure applies it.
        return analysis with { Contribution = _contributions.Fingerprint(analysis), Items = _items.Fingerprint(analysis) };
    }
}
