// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ReachableMethods.ReachableFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ReachableMethods;

// The types the original body's reachable code constructed that the optimized body does not, which stay required.
public sealed class RemovedConstructionFinderTests
{
    private static readonly CliTypeIdentity A = Type("A");
    private static readonly CliTypeIdentity B = Type("B");
    private static readonly CliTypeIdentity C = Type("C");
    private static readonly CliTypeIdentity D = Type("D");
    private static readonly CliTypeIdentity T = Type("T");
    private static readonly CliTypeIdentity U = Type("U");

    private readonly Graphs _graphs = new();
    private readonly Partitioner _partitioner = new();
    private readonly Analyzer _analyzer = new();

    private static readonly CilMethodBody TwoAllocations = Body(
        At(0, CilOperation.NewObject), At(1, CilOperation.NewObject), At(2, CilOperation.Return));

    private static readonly CilMethodBody OneAllocation = Body(At(0, CilOperation.NewObject), At(1, CilOperation.Return));

    [Fact]
    public void WhatTheOriginalBodyConstructedAndTheOptimizedOneDoesNotIsRemoved()
    {
        _analyzer.Result = Facts([A, B], [C]);

        var removed = Create().Find(Method, Optimized(), Facts([A]));

        Assert.Equal([B, C], removed.Unguarded);
        Assert.Empty(removed.Guarded);
        Assert.Same(TwoAllocations, _graphs.Received);
        Assert.Same(TwoAllocations, _analyzer.Received!.Body);
        Assert.Same(Method, _analyzer.Received.Method);
        Assert.True(_analyzer.Received.Groups.IsEmpty);
        Assert.Equal(0, _analyzer.Received.GroupCount);
    }

    [Fact]
    public void WhatTheOptimizedBodysComparisonsStillConstructAndAllocateIsKept()
    {
        _analyzer.Result = Facts([A, B], [C, D]);

        var removed = Create().Find(Method, Optimized(), Facts([A], null, [Facts([B]), Facts(null, [D])]));

        Assert.Equal([C], removed.Unguarded);
    }

    [Fact]
    public void WhatOnlyAComparisonsGuardedCodeConstructedIsRemovedByTheComparisonsType()
    {
        _partitioner.Result = new([new(Site(T), -1), new(Site(T), -1), new(Site(U), -1)], [0, 1, 2, 3]);
        _analyzer.Result = Facts([A, B], [], [Facts([B, C]), Facts([D]), Facts([A])]);

        var removed = Create().Find(Method, Optimized(), Facts());

        Assert.Equal([A, B], removed.Unguarded);
        Assert.Equal([T], removed.Guarded.Keys);
        Assert.Equal([C, D], removed.Guarded[T].Order(Comparer<CliTypeIdentity>.Create((left, right) => string.CompareOrdinal(left.ToString(), right.ToString()))));
        Assert.Same(_graphs.Graph, _partitioner.Received);
        Assert.Equal(_partitioner.Result.Instructions, _analyzer.Received!.Groups);
        Assert.Equal(3, _analyzer.Received.GroupCount);
    }

    [Fact]
    public void ABodyTheOptimizerLeftAsItWasRemovesNothing()
    {
        var removed = Create().Find(Method, new(Managed(TwoAllocations), Managed(TwoAllocations), true), Facts());

        Assert.Empty(removed.Unguarded);
        Assert.Empty(removed.Guarded);
        Assert.Equal(0, _analyzer.Calls);
    }

    [Fact]
    public void ABodyThatLostNoAllocationRemovesNothing()
    {
        var removed = Create().Find(Method, new(Managed(OneAllocation), Managed(Body(At(0, CilOperation.NewObject), At(1, CilOperation.Return))), false), Facts());

        Assert.Empty(removed.Unguarded);
        Assert.Equal(0, _analyzer.Calls);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new RemovedConstructionFinder(null!, _partitioner, _analyzer, new UnreachableCodeEraser(new UnreachableInstructionEraser())));
        Assert.Throws<ArgumentNullException>(() => new RemovedConstructionFinder(_graphs, null!, _analyzer, new UnreachableCodeEraser(new UnreachableInstructionEraser())));
        Assert.Throws<ArgumentNullException>(() => new RemovedConstructionFinder(_graphs, _partitioner, null!, new UnreachableCodeEraser(new UnreachableInstructionEraser())));
        Assert.Throws<ArgumentNullException>(() => new RemovedConstructionFinder(_graphs, _partitioner, _analyzer, null!));
        Assert.Throws<ArgumentNullException>(() => Create().Find(null!, Optimized(), Facts()));
        Assert.Throws<ArgumentNullException>(() => Create().Find(Method, null!, Facts()));
        Assert.Throws<ArgumentNullException>(() => Create().Find(Method, Optimized(), null!));
    }

    private RemovedConstructionFinder Create() => new(_graphs, _partitioner, _analyzer, new UnreachableCodeEraser(new UnreachableInstructionEraser()));

    private static OptimizedBody Optimized() => new(Managed(TwoAllocations), Managed(OneAllocation), false);

    private sealed class Graphs : IControlFlowGraphBuilder
    {
        public CilMethodBody? Received { get; private set; }

        public ControlFlowGraph? Graph { get; private set; }

        public ControlFlowGraph Build(CilMethodBody methodBody)
        {
            Received = methodBody;
            return Graph = new ControlFlowGraphBuilderFactory().Create().Build(methodBody);
        }
    }

    private sealed class Partitioner : ITypeSwitchPartitioner
    {
        public TypeSwitchPartition? Result { get; set; }

        public ControlFlowGraph? Received { get; private set; }

        public TypeSwitchPartition? Partition(ControlFlowGraph graph)
        {
            Received = graph;
            return Result;
        }
    }

    private sealed class Analyzer : IReachabilityInstructionAnalyzer
    {
        public ReachabilityInstructionAnalysis Result { get; set; } = Facts();

        public int Calls { get; private set; }

        public ReachabilityInstructionRequest? Received { get; private set; }

        public ReachabilityInstructionAnalysis Analyze(ReachabilityInstructionRequest request)
        {
            Calls++;
            Received = request;
            return Result;
        }
    }
}
