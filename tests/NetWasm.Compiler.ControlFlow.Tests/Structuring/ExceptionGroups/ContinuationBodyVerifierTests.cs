// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// Whether a group's continuations can each be laid out up to the block where they meet. The group's code is 0 and 1.
public sealed class ContinuationBodyVerifierTests
{
    private readonly ExceptionGroupSource _group = Group(Finally(0, 1));

    [Fact]
    public void EveryInputIsNeeded()
    {
        var verifier = new ContinuationBodyVerifier();
        Assert.Throws<ArgumentNullException>("inputs", () => { verifier.Verify(null!, _group, Running(), 5); });
        Assert.Throws<ArgumentNullException>("group", () => { verifier.Verify(Inputs(Tree(_group)), null!, Running(), 5); });
        Assert.Throws<ArgumentNullException>("running", () => { verifier.Verify(Inputs(Tree(_group)), _group, null!, 5); });
    }

    // 2 and 3 meet at 5, by 4 or not.
    [Theory]
    [InlineData(2, 9, true)]
    [InlineData(6, 9, false)]
    [InlineData(2, 5, false)]
    public void TheJoinIsAfterTheGroupInTheCodeItIsIn(int extent, int end, bool canBe) =>
        Assert.Equal(canBe, Verify(State([(2, 4), (3, 5), (4, 5), (5, 6)]), 5, end: end, group: Group(Finally(0, extent - 1))));

    // 6 is code of 3 that comes after the join in the method. It goes back to the join, ends there, or goes on with the loop;
    // or it is code after the join too, which 3 reaches past it.
    [Theory]
    [InlineData(5, true)]
    [InlineData(-1, true)]
    [InlineData(9, true)]
    [InlineData(7, false)]
    public void CodeAfterTheJoinLeadsToItOrEnds(int next, bool canBe)
    {
        (int, int)[] flow = [(2, 5), (3, 5), (3, 6), (5, 7), (7, 8)];

        Assert.Equal(canBe, Verify(State(next < 0 ? flow : [.. flow, (6, next)]), 5, stops: [9]));
    }

    // 4 and 5 are a loop: entered at 4 on the way to 5, going on after 5 leads back into code laid out with 2. Entered at 5
    // it is whole after the join. A loop around the group as well is the loop the continuations are in.
    [Theory]
    [InlineData(4, false, false)]
    [InlineData(5, false, true)]
    [InlineData(4, true, true)]
    public void TheJoinIsNotInsideALoopTheContinuationsEnter(int header, bool holdsTheGroup, bool canBe)
    {
        var state = State([(2, header), (3, header), (4, 5), (5, 4), (header, 6)]);
        state.LoopsByHeader[header] = holdsTheGroup ? Loop(header, exit: 6, 0, 4, 5) : Loop(header, exit: 6, 4, 5);

        Assert.Equal(canBe, Verify(state, 5));
    }

    // The same with a dispatcher for the loop; one around the group as well is the loop the continuations are in.
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void TheJoinIsNotInsideADispatcherTheContinuationsEnter(bool holdsTheGroup, bool canBe)
    {
        var state = State([(2, 4), (3, 4), (4, 5), (5, 4), (5, 6)]);
        state.DispatchersByNode[5] = holdsTheGroup ? [0, 4, 5] : [4, 5];

        Assert.Equal(canBe, Verify(state, 5));
    }

    // 6 goes on to 8 and ends there, which the code from the join on, 5 and 7, doesn't come to.
    [Fact]
    public void CodeAfterTheJoinThatOnlyOneComesToIsItsOwn() =>
        Assert.True(Verify(State([(2, 5), (3, 5), (3, 6), (6, 8), (5, 7)]), 5));

    private bool Verify(ControlFlowStructuringState state, int join, int end = 9, int[]? stops = null, ExceptionGroupSource? group = null) =>
        new ContinuationBodyVerifier().Verify(Inputs(Tree(group ?? _group), state), group ?? _group, Running(end, stops ?? []), join);

    private static RunningContinuations Running(int end = 9, params int[] stops) => new([2, 3], [.. stops], 2, end);
}
