// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// Which continuations of a group end where they meet, and where those they are asked about lie.
public sealed class ContinuationJoinerTests
{
    // The group's code ends at 5; the loop's blocks are 0, 6, 7 and 8, its next step is 0 and its exit 9.
    private static readonly LoopRegion s_loop = Loop(header: 0, exit: 9, 6, 7, 8);
    private readonly ExceptionGroupSource _group = Group(Finally(1, 3));
    private readonly Candidates _candidates = new();
    private readonly Bodies _bodies = new();
    private readonly Alone _alone = new();
    private readonly Next _next = new();
    private const int Boundary = 9;

    [Fact]
    public void EveryPartAndInputIsNeeded()
    {
        Assert.Throws<ArgumentNullException>("candidates", () => new ContinuationJoiner(null!, _bodies, _alone, _next));
        Assert.Throws<ArgumentNullException>("bodies", () => new ContinuationJoiner(_candidates, null!, _alone, _next));
        Assert.Throws<ArgumentNullException>("selfContained", () => new ContinuationJoiner(_candidates, _bodies, null!, _next));
        Assert.Throws<ArgumentNullException>("nextProtectedBlock", () => new ContinuationJoiner(_candidates, _bodies, _alone, null!));
        var joiner = new ContinuationJoiner(_candidates, _bodies, _alone, _next);
        Assert.Throws<ArgumentNullException>("inputs", () => { joiner.Join(null!, _group, [], Boundary); });
        Assert.Throws<ArgumentNullException>("group", () => { joiner.Join(Inputs(Tree(_group)), null!, [], Boundary); });
        Assert.Throws<ArgumentNullException>("targets", () => { joiner.Join(Inputs(Tree(_group)), _group, null!, Boundary); });
    }

    // The first of the blocks where they meet that can be laid out so: both continuations are asked for up to the method's
    // end, from the group's on.
    [Fact]
    public void ContinuationsInALoopEndWhereTheyMeet()
    {
        _candidates.Ranked = [7, 8];
        _bodies.Refused = 7;

        var joined = Join(new(6, s_loop, null), new(7, s_loop, 9));

        Assert.Equal(8, joined.Join);
        Assert.Equal([(6, MethodEnd, 8), (7, MethodEnd, 8)], Ends(joined));
        Assert.Equal("6,7 without 0,9 in 0,6,7,8", _candidates.Asked);
        Assert.Equal(["6,7 without 0,9 from 5 to 10 at 7", "6,7 without 0,9 from 5 to 10 at 8"], _bodies.Asked);
    }

    // One whose code ends by itself keeps it, and the others meet without it.
    [Fact]
    public void AContinuationThatEndsByItselfMeetsNone()
    {
        _candidates.Ranked = [8];
        _alone.Found = [6];

        var joined = JoinNested(ExceptionScopeKind.Handler, oneRange: false, new(6, null, 7), new(7, null, 7), new(8, null, 9));

        Assert.Equal("6,7,8 in 6,7,8", _alone.Asked);
        Assert.Equal("7,8 without  in 0,1,2,3,4,5,6,7,8,9", _candidates.Asked);
        Assert.Equal([(6, 7, null), (7, 9, 8), (8, null, 8)], Ends(joined));
    }

    // One that starts where the others go on has no code; a target before the group's end has code from there.
    [Fact]
    public void AContinuationAtTheJoinHasNoCode()
    {
        _candidates.Ranked = [7];

        var joined = Join(new(3, s_loop, null), new(7, s_loop, 9));

        Assert.Equal([(3, MethodEnd, 7), (7, null, 7)], Ends(joined));
        Assert.EndsWith("from 3 to 10 at 7", Assert.Single(_bodies.Asked), StringComparison.Ordinal);
    }

    // The ones for the loop's next step and its exit go on there. The first is after the group no longer, so it needs an end
    // to branch from; another one, and one out of the loop, stay as they are.
    [Fact]
    public void ContinuationsThatLeaveTheLoopOrItsStepAreNotJoined()
    {
        _candidates.Ranked = [8];

        var joined = Join(new(0, s_loop, null), new(6, s_loop, 9), new(7, s_loop, 9), new(9, s_loop, 9), new(5, null, 7));

        Assert.Equal([(0, MethodEnd, null), (6, MethodEnd, 8), (7, MethodEnd, 8), (9, 9, null), (5, 7, null)], Ends(joined));
        Assert.Equal("6,7 without 0,9 in 0,6,7,8", _candidates.Asked);
    }

    [Fact]
    public void AFirstContinuationWithAnEndKeepsIt()
    {
        _candidates.Ranked = [8];

        Assert.Equal((9, 4, null), Ends(Join(new(9, s_loop, 4), new(6, s_loop, 9), new(7, s_loop, 9)))[0]);
    }

    // In a handler of its parent, 6 to 9, or in the parent's code laid out in one range, a group in no loop is joined over all
    // the blocks; what it leaves its parent for isn't in the scope.
    [Theory]
    [InlineData(ExceptionScopeKind.Handler, false)]
    [InlineData(ExceptionScopeKind.Protected, true)]
    public void ContinuationsInsideAnotherGroupEndWhereTheyMeet(object kind, bool oneRange)
    {
        _candidates.Ranked = [8];

        var joined = JoinNested((ExceptionScopeKind)kind, oneRange, new(9, null, null), new(6, null, 9), new(7, null, 9), new(5, null, 6));

        Assert.Equal(8, joined.Join);
        Assert.Equal([(9, null, null), (6, 9, 8), (7, 9, 8), (5, 6, null)], Ends(joined));
        Assert.Equal("6,7 without  in 0,1,2,3,4,5,6,7,8,9", _candidates.Asked);
        Assert.EndsWith("from 5 to 9 at 8", Assert.Single(_bodies.Asked), StringComparison.Ordinal);
    }

    // The loop is that of the continuations in the scope: one that leaves the parent may go on in a loop around it.
    [Fact]
    public void AContinuationOutOfTheParentDoesNotGiveTheLoop()
    {
        _candidates.Ranked = [8];

        var joined = JoinNested(ExceptionScopeKind.Handler, oneRange: false, new(9, s_loop, null), new(6, null, 9), new(7, null, 9));

        Assert.Equal([(9, null, null), (6, 9, 8), (7, 9, 8)], Ends(joined));
    }

    [Fact]
    public void AGroupLaidOutAsAPartIsLeftAsItIs() =>
        AssertLeft(targets => JoinNested(ExceptionScopeKind.Protected, false, targets), new(6, s_loop, null), new(7, s_loop, 9));

    // A dispatcher takes the continuations of one that is in nothing.
    [Fact]
    public void AGroupInNoLoopAndNoOtherIsLeftAsItIs() => AssertLeft(Join, new(6, null, 9), new(7, null, 9));

    // Only one runs on, or they meet nowhere. The sequence goes on at the start of the one that leads to the next protected
    // block, unless it can't be laid out so. It follows the first one anyway.
    [Theory]
    [InlineData(true, 7, -1, 7)]
    [InlineData(false, 7, -1, 7)]
    [InlineData(true, 7, 7, null)]
    [InlineData(true, 6, -1, null)]
    [InlineData(true, null, -1, null)]
    public void WhereTheyDoNotMeetTheCodeGoesOnWithTheWayToTheNextProtectedBlock(bool firstEnds, int? leads, int refused, int? join)
    {
        _alone.Found = firstEnds ? [6] : [];
        _next.Leading = leads;
        _bodies.Refused = refused;

        var joined = Join(new(6, s_loop, null), new(7, s_loop, 9));

        Assert.Equal(join, joined.Join);
        Assert.Equal(join is null ? [(6, null, null), (7, 9, null)] : [(6, MethodEnd, firstEnds ? null : 7), (7, null, 7)], Ends(joined));
        Assert.Equal("7 from 5 to 9 without 0,9", _next.Asked);
    }

    // The first one leaves the loop, so it has none; the loop is that of the others.
    [Fact]
    public void AFirstContinuationOutOfTheLoopLeavesTheOthersInIt()
    {
        _candidates.Ranked = [8];

        var joined = Join(new(5, null, 9), new(6, s_loop, 9), new(7, s_loop, 9), new(8, Loop(header: 6, exit: 9, 1, 2, 3, 4, 5, 7, 8), 9));

        Assert.Equal([(5, 9, null), (6, MethodEnd, 8), (7, MethodEnd, 8), (8, 9, null)], Ends(joined));
        Assert.Equal("6,7 without 0,9 in 0,6,7,8", _candidates.Asked);
    }

    [Fact]
    public void ContinuationsThatAllEndByThemselvesMeetNone()
    {
        _alone.Found = [6, 7];

        AssertLeft(Join, new(6, s_loop, null), new(7, s_loop, 9));
    }

    [Fact]
    public void OneContinuationThatRunsOnMeetsNone()
    {
        AssertLeft(Join, new ContinuationTarget(6, s_loop, null));
        AssertLeft(Join, new(6, s_loop, null), new(9, s_loop, 9));
        AssertLeft(Join, new(6, s_loop, null), new(7, Loop(header: 5, exit: 9, 7), 9));
        AssertLeft(Join, new(0, s_loop, null), new(9, s_loop, 9));
    }

    [Fact]
    public void ContinuationsThatMeetNowhereAreLeftAsTheyAre()
    {
        var targets = new ContinuationTarget[] { new(6, s_loop, null), new(7, s_loop, 9) };
        _candidates.Ranked = [8];
        _bodies.Refused = 8;

        var joined = Join(targets);

        Assert.Same(targets, joined.Targets);
        Assert.Null(joined.Join);
    }

    private void AssertLeft(Func<ContinuationTarget[], JoinedContinuations> join, params ContinuationTarget[] targets)
    {
        _candidates.Ranked = [8];

        var joined = join(targets);

        Assert.Same(targets, joined.Targets);
        Assert.Null(joined.Join);
        Assert.Null(_candidates.Asked);
    }

    private JoinedContinuations Join(params ContinuationTarget[] targets) =>
        new ContinuationJoiner(_candidates, _bodies, _alone, _next).Join(Inputs(Tree(_group)), _group, targets, Boundary);

    private JoinedContinuations JoinNested(ExceptionScopeKind kind, bool oneRange, params ContinuationTarget[] targets)
    {
        var parent = Group(Finally(1, 8));
        var child = Group(Finally(2, 2));
        return new ContinuationJoiner(_candidates, _bodies, _alone, _next).Join(
            Inputs(Tree(parent, (child, new ExceptionScope(kind, 0, 6, 9))), oneRange: oneRange ? new HashSet<ExceptionGroupSource> { parent } : null),
            child, targets, Boundary);
    }

    private static (int Offset, int? End, int? Join)[] Ends(JoinedContinuations joined) =>
        [.. joined.Targets.Select(target => (target.Offset, target.End, target.Join))];

    private static string Text(IEnumerable<int> blocks) => string.Join(",", blocks.Order());

    private sealed class Candidates : IExitJoinCandidateRanker
    {
        public int[] Ranked { get; set; } = [];

        public string? Asked { get; private set; }

        public IEnumerable<int> Rank(ControlFlowGraph graph, IReadOnlyCollection<int> exits, ImmutableHashSet<int> loop,
            ImmutableHashSet<int> allowed)
        {
            Asked = $"{Text(exits)} without {Text(loop)} in {Text(allowed)}";
            return Ranked;
        }
    }

    private sealed class Alone : ISelfContainedWayFinder
    {
        public ImmutableHashSet<int> Found { get; set; } = [];

        public string? Asked { get; private set; }

        public ImmutableHashSet<int> Find(ControlFlowGraph graph, IReadOnlyCollection<int> entries, Func<int, bool> isCode)
        {
            Asked = $"{Text(entries)} in {Text(graph.ReachableBlocks.Where(isCode))}";
            return Found;
        }
    }

    private sealed class Next : INextProtectedBlockWayFinder
    {
        public int? Leading { get; set; }

        public string? Asked { get; private set; }

        public IReadOnlyList<int> Find(ControlFlowGraph graph, IReadOnlyCollection<int> entries, int start, int boundary,
            ImmutableHashSet<int> stops)
        {
            Asked = $"{Text(entries)} from {start} to {boundary} without {Text(stops)}";
            return [.. entries.Where(entry => entry == Leading)];
        }
    }

    private sealed class Bodies : IContinuationBodyVerifier
    {
        public int Refused { get; set; } = -1;

        public List<string> Asked { get; } = [];

        public bool Verify(ExceptionGroupInputs inputs, ExceptionGroupSource group, RunningContinuations running, int join)
        {
            Asked.Add($"{Text(running.Entries)} without {Text(running.Stops)} from {running.Start} to {running.End} at {join}");
            return join != Refused;
        }
    }
}
