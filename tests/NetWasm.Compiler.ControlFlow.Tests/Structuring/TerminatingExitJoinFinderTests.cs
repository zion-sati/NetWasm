// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// Where a loop's exits meet once the paths that end the region are set aside: the nearest candidate that every exit's
// paths arrive at or end before.
public sealed class TerminatingExitJoinFinderTests
{
    private readonly TerminatingExitJoinFinder _finder = ExitJoinGraphs.Finder();

    [Fact]
    public void ExitsMeetWhereTheirPathsThatDoNotLeaveGo()
    {
        var (graph, exits, loop, allowed) = ExitJoinGraphs.Protected();

        var join = _finder.Find(graph, exits, loop, allowed);

        Assert.Equal(7, graph.GetBlock(Assert.NotNull(join)).StartOffset);
    }

    // A return or a throw ends the region.
    [Theory]
    [InlineData(CilOperation.Return)]
    [InlineData(CilOperation.Throw)]
    public void APathThatReturnsEndsTheRegionToo(CilOperation conditionExitEnd)
    {
        var graph = ExitJoinGraphs.Unprotected(conditionExitEnd);
        int Block(int offset) => graph.GetBlockAtOffset(offset).Index;

        var join = _finder.Find(graph, [Block(5), Block(7)], [Block(1), Block(3)], graph.ReachableBlocks);

        Assert.Equal(7, graph.GetBlock(Assert.NotNull(join)).StartOffset);
    }

    // The same loop in a finally handler, the condition's exit going on to 8 or ending the handler at 10: an endfinally
    // is neither a return nor a throw, so that path neither arrives nor ends the region, and there is no join.
    [Fact]
    public void APathThatEndsAHandlerHasNoJoin()
    {
        var (graph, exits, loop, handler) = ExitJoinGraphs.Handler();

        Assert.Null(_finder.Find(graph, exits, loop, handler));
    }

    // Only a leave may go out of the allowed blocks: a conditional branch out of them has no join.
    [Fact]
    public void ABranchOutOfTheAllowedBlocksOtherThanALeaveHasNoJoin()
    {
        var graph = ExitJoinGraphs.Unprotected(CilOperation.Return);
        int Block(int offset) => graph.GetBlockAtOffset(offset).Index;

        Assert.Null(_finder.Find(graph, [Block(5), Block(7)], [Block(1), Block(3)], graph.ReachableBlocks.Remove(Block(9))));
    }

    [Fact]
    public void APathBackIntoTheLoopHasNoJoin()
    {
        var (graph, exits, loop, allowed) = ExitJoinGraphs.Protected(CilOperation.Branch);

        Assert.Null(_finder.Find(graph, exits, loop, allowed));
    }

    [Fact]
    public void OneExitNeedsNoJoin()
    {
        var (graph, exits, loop, allowed) = ExitJoinGraphs.Protected();

        Assert.Null(_finder.Find(graph, [exits[0]], loop, allowed));
    }

    // The finder asks nothing of its collaborators for exits that cannot have a join.
    [Fact]
    public void AnExitInsideTheLoopAsksNothing()
    {
        var (graph, exits, loop, allowed) = ExitJoinGraphs.Protected();
        var candidates = new FixedCandidates([1, 2]);
        var paths = new RecordedPaths(accepts: (_, _) => true);

        var join = new TerminatingExitJoinFinder(candidates, paths).Find(graph, [exits[0], loop.First()], loop, allowed);

        Assert.Null(join);
        Assert.Equal(0, candidates.Asked);
        Assert.Empty(paths.Checks);
    }

    [Fact]
    public void AnExitOutsideTheAllowedBlocksAsksNothing()
    {
        var (graph, exits, loop, allowed) = ExitJoinGraphs.Protected();
        var candidates = new FixedCandidates([1, 2]);
        var paths = new RecordedPaths(accepts: (_, _) => true);

        var join = new TerminatingExitJoinFinder(candidates, paths).Find(graph, exits, loop, allowed.Remove(exits[1]));

        Assert.Null(join);
        Assert.Equal(0, candidates.Asked);
    }

    // The join is the first candidate that every exit's paths arrive at or end before; a candidate one exit rejects is
    // skipped, and the exits after the rejecting one are not asked.
    [Fact]
    public void TheFirstCandidateEveryExitAcceptsIsTheJoin()
    {
        var (graph, exits, loop, allowed) = ExitJoinGraphs.Protected();
        var paths = new RecordedPaths(accepts: (exit, join) => join == 30 || exit == exits[1]);

        var join = new TerminatingExitJoinFinder(new FixedCandidates([10, 20, 30, 40]), paths).Find(graph, exits, loop, allowed);

        Assert.Equal(30, join);
        Assert.Equal([(exits[0], 10), (exits[0], 20), (exits[0], 30), (exits[1], 30)], paths.Checks);
    }

    [Fact]
    public void NoCandidateEveryExitAcceptsMeansNoJoin()
    {
        var (graph, exits, loop, allowed) = ExitJoinGraphs.Protected();

        var join = new TerminatingExitJoinFinder(new FixedCandidates([10, 20]), new RecordedPaths(accepts: (_, _) => false))
            .Find(graph, exits, loop, allowed);

        Assert.Null(join);
    }

    private sealed class FixedCandidates(int[] candidates) : IExitJoinCandidateRanker
    {
        public int Asked { get; private set; }

        public IReadOnlyList<int> Rank(ControlFlowGraph graph, IReadOnlyCollection<int> exits, ImmutableHashSet<int> loop,
            ImmutableHashSet<int> allowed)
        {
            Asked++;
            return candidates;
        }
    }

    private sealed class RecordedPaths(Func<int, int, bool> accepts) : IExitJoinPathVerifier
    {
        public List<(int Exit, int Join)> Checks { get; } = [];

        public bool Verify(ControlFlowGraph graph, int exit, int join, ImmutableHashSet<int> loop,
            ImmutableHashSet<int> allowed)
        {
            Checks.Add((exit, join));
            return accepts(exit, join);
        }
    }
}
