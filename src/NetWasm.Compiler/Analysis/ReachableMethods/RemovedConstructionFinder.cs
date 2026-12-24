// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReachableMethods;

// Managed optimization may remove an allocation (an unused newobj); the types the original body's reachable code
// constructed and the optimized one does not stay required. The original body is analyzed again only when a newobj went. A
// type only a comparison's guarded code constructed is required once that comparison's type is (by type: the original's
// comparisons are not the optimized body's), and with the unguarded ones where the optimized body no longer compares with
// that type.
internal sealed class RemovedConstructionFinder(
    IControlFlowGraphBuilder graphBuilder,
    ITypeSwitchPartitioner typeSwitches,
    IReachabilityInstructionAnalyzer instructionAnalyzer,
    IUnreachableCodeEraser eraser) : IRemovedConstructionFinder
{
    private readonly IControlFlowGraphBuilder _graphBuilder = graphBuilder ?? throw new ArgumentNullException(nameof(graphBuilder));
    private readonly ITypeSwitchPartitioner _typeSwitches = typeSwitches ?? throw new ArgumentNullException(nameof(typeSwitches));
    private readonly IReachabilityInstructionAnalyzer _instructionAnalyzer = instructionAnalyzer ?? throw new ArgumentNullException(nameof(instructionAnalyzer));
    private readonly IUnreachableCodeEraser _eraser = eraser ?? throw new ArgumentNullException(nameof(eraser));

    public RemovedConstructions Find(MethodInstanceModel method, OptimizedBody bodies, ReachabilityInstructionAnalysis optimizedFacts)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(bodies);
        ArgumentNullException.ThrowIfNull(optimizedFacts);
        var optimized = bodies.Final.Body;
        var original = bodies.Unoptimized
            ? optimized
            : _eraser.Erase(bodies.Original.Body, bodies.Original.ControlFlow.Graph);
        var none = ImmutableDictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>>.Empty;
        if (ReferenceEquals(original, optimized) || Count(optimized) >= Count(original))
        {
            return new([], none);
        }
        var partition = _typeSwitches.Partition(_graphBuilder.Build(original));
        var before = _instructionAnalyzer.Analyze(partition is null
            ? new(method, original)
            : new(method, original) { Groups = partition.Instructions, GroupCount = partition.Groups.Length });
        var after = new HashSet<CliTypeIdentity>();
        foreach (var facts in optimizedFacts.Guarded.Prepend(optimizedFacts))
        {
            after.UnionWith(facts.ConstructedTypes);
            after.UnionWith(facts.AllocatedTypes);
        }
        var unguarded = Removed(before).ToHashSet();
        var guarded = new Dictionary<CliTypeIdentity, HashSet<CliTypeIdentity>>();
        for (var group = 0; group < before.Guarded.Length; group++)
        {
            var type = partition!.Groups[group].Site.Type;
            if (!guarded.TryGetValue(type, out var set)) guarded.Add(type, set = []);
            set.UnionWith(Removed(before.Guarded[group]).Where(removed => !unguarded.Contains(removed)));
        }
        return new([.. unguarded], guarded.Where(pair => pair.Value.Count > 0)
            .ToImmutableDictionary(pair => pair.Key, pair => pair.Value.ToImmutableArray()));
        IEnumerable<CliTypeIdentity> Removed(ReachabilityInstructionAnalysis facts) =>
            facts.ConstructedTypes.Concat(facts.AllocatedTypes).Where(type => !after.Contains(type)).Distinct();
    }

    private static int Count(CilMethodBody body) =>
        body.Instructions.Count(instruction => instruction.Operation == CilOperation.NewObject);
}
