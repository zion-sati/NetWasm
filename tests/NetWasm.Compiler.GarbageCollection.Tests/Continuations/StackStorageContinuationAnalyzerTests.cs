// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.Continuations;
using static NetWasm.Compiler.GarbageCollection.Tests.Continuations.ContinuationFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.Continuations;

// What the analyzer gives its actors, and the edges it freezes.
public sealed class StackStorageContinuationAnalyzerTests
{
    // A call and a leave in a try with a filter that calls (2..4), its handler (5..6), a finally (7..8), the end (9), and
    // an unreachable leave and return (10, 11).
    private static readonly ManagedMethodBody Method = Body(
        [Call(0), I(1, CilOperation.Leave, 9), I(2, CilOperation.Pop), Constant(3), I(4, CilOperation.EndFilter),
         I(5, CilOperation.Pop), I(6, CilOperation.Leave, 9), I(7, CilOperation.Nop), I(8, CilOperation.EndFinally),
         I(9, CilOperation.Return), I(10, CilOperation.Leave, 9)],
        [Filter(0, 2, 2, 5, 2), Cleanup(CilExceptionRegionKind.Finally, 0, 7, 7, 2), Cleanup(CilExceptionRegionKind.Fault, 0, 7, 7, 2)]);

    private readonly Finders _finders = new();
    private readonly Writers _writers = new();

    private StackStorageContinuations Analyze(ManagedMethodBody method) =>
        new StackStorageContinuationAnalyzer(_finders, _finders, _finders, _writers, _writers, new ExceptionalTransferClassifier()).Analyze(method);

    [Fact]
    public void RoutesStartAtEveryReachableBlockAndLeave()
    {
        Analyze(Method);

        Assert.DoesNotContain(Block(Method, 10), Method.ControlFlow.Graph.ReachableBlocks);
        Assert.Equal([0, 1, 2, 5, 6, 7, 9], _finders.Origins!.Order());
        Assert.Equal(Blocks(Method, 0, 2, 5, 7, 9), _finders.EndCandidates);
        Assert.Equal(Blocks(Method, 0, 2, 5, 7, 9), _finders.FilterCandidates);
    }

    [Fact]
    public void TheFlowHoldsTheCleanupsOfEachChainAndTheGraphsEdges()
    {
        Analyze(Method);

        var flow = _writers.Flow!;
        Assert.Equal([0, 1, 2], flow.Chains[0]);
        Assert.Equal([1, 2], flow.CleanupChains[0]);
        Assert.Equal(Method.Body.ExceptionRegions, flow.Regions);
        Assert.Same(Method.ControlFlow.Graph, flow.Graph);
        Assert.Contains(Block(Method, 0), flow.Throwing);
        Assert.DoesNotContain(Block(Method, 9), flow.Throwing);
    }

    [Fact]
    public void LeavesAreWrittenFirstThenTheThrowingBlocksOutsideFilters()
    {
        var method = Body([I(0, CilOperation.LoadNull), I(1, CilOperation.Throw), Call(2), I(3, CilOperation.Pop), Constant(4),
            I(5, CilOperation.EndFilter), I(6, CilOperation.Pop), I(7, CilOperation.Leave, 8), I(8, CilOperation.Return)],
            [Filter(0, 2, 2, 6, 2)]);
        _finders.Filter = Blocks(method, 2);

        Analyze(method);

        Assert.Equal([$"leave {Block(method, 6)}", $"throw {Block(method, 0)}"], _writers.Written);
        Assert.Contains(Block(method, 2), _writers.Flow!.Throwing);
    }

    [Fact]
    public void TheEdgesAreOrderedByBlockThenByWhetherTheyResetTheStack()
    {
        var method = Body([I(0, CilOperation.LoadNull), I(1, CilOperation.Throw), I(2, CilOperation.Pop), I(3, CilOperation.Leave, 4),
            I(4, CilOperation.Return)], [Catch(0, 2, 2, 2)]);
        var last = Block(method, 4);
        _writers.Edges = [new(last, true), new(last, false), new(0, true)];

        var continuations = Analyze(method);

        Assert.Equal([new(0, true), new(last, false), new(last, true)], continuations.Exceptional[Block(method, 0)]);
        Assert.Equal([new(0, true), new(last, false), new(last, true)], continuations.Normal[Block(method, 2)]);
        Assert.Equal(method.ControlFlow.Graph.Blocks.Length, continuations.Normal.Count);
        Assert.Empty(continuations.Exceptional[last]);
    }

    [Fact]
    public void RejectsWhatIsMissing()
    {
        Assert.Throws<ArgumentNullException>("chains", () => new StackStorageContinuationAnalyzer(null!, _finders, _finders, _writers, _writers, new ExceptionalTransferClassifier()));
        Assert.Throws<ArgumentNullException>("cleanupEnds", () => new StackStorageContinuationAnalyzer(_finders, null!, _finders, _writers, _writers, new ExceptionalTransferClassifier()));
        Assert.Throws<ArgumentNullException>("filterBlocks", () => new StackStorageContinuationAnalyzer(_finders, _finders, null!, _writers, _writers, new ExceptionalTransferClassifier()));
        Assert.Throws<ArgumentNullException>("leaves", () => new StackStorageContinuationAnalyzer(_finders, _finders, _finders, null!, _writers, new ExceptionalTransferClassifier()));
        Assert.Throws<ArgumentNullException>("throws", () => new StackStorageContinuationAnalyzer(_finders, _finders, _finders, _writers, null!, new ExceptionalTransferClassifier()));
        Assert.Throws<ArgumentNullException>("transfers", () => new StackStorageContinuationAnalyzer(_finders, _finders, _finders, _writers, _writers, null!));
        Assert.Throws<ArgumentNullException>("method", () => Analyze(null!));
    }

    // Every origin in every region, and the filter blocks the test gives.
    private sealed class Finders : ITryChainFinder, ICleanupEndFinder, IFilterBlockFinder
    {
        public IReadOnlySet<int>? Origins { get; private set; }

        public IReadOnlyList<BasicBlock>? EndCandidates { get; private set; }

        public IReadOnlyList<BasicBlock>? FilterCandidates { get; private set; }

        public BasicBlock[] Filter { get; set; } = [];

        IReadOnlyDictionary<int, int[]> ITryChainFinder.Find(ImmutableArray<CilExceptionRegion> regions, IReadOnlySet<int> origins)
        {
            Origins = origins;
            return origins.ToDictionary(origin => origin, _ => Enumerable.Range(0, regions.Length).ToArray());
        }

        IReadOnlyList<IReadOnlyList<BasicBlock>> ICleanupEndFinder.Find(
            ImmutableArray<CilExceptionRegion> regions, IReadOnlyList<BasicBlock> blocks)
        {
            EndCandidates = blocks;
            return [];
        }

        IReadOnlyList<IReadOnlyList<BasicBlock>> IFilterBlockFinder.Find(
            ImmutableArray<CilExceptionRegion> regions, IReadOnlyList<BasicBlock> blocks)
        {
            FilterCandidates = blocks;
            return [Filter];
        }
    }

    // Adds the test's edges to each block written.
    private sealed class Writers : ILeaveEdgeWriter, IThrowEdgeWriter
    {
        public ExceptionFlow? Flow { get; private set; }

        public List<string> Written { get; } = [];

        public StackStorageFlowEdge[] Edges { get; set; } = [];

        void ILeaveEdgeWriter.Write(ExceptionFlow flow, BasicBlock block)
        {
            Written.Add($"leave {block.Index}");
            flow.Normal[block.Index].Clear();
            flow.Normal[block.Index].UnionWith(Edges);
        }

        void IThrowEdgeWriter.Write(ExceptionFlow flow, BasicBlock block)
        {
            Flow = flow;
            Written.Add($"throw {block.Index}");
            flow.Exceptional[block.Index].UnionWith(Edges);
        }
    }
}
