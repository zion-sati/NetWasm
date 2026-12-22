// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.TerminalFrames.TerminalFrameFixture;

namespace NetWasm.Compiler.Wasm.Tests.TerminalFrames;

public sealed class FramedSideSelectorTests
{
    private sealed class Unframed(bool answer) : IUnframedRootDecider
    {
        public string? Asked { get; private set; }

        public bool Decide(TerminalFrameFacts facts, IReadOnlySet<StructuredBlockId> unframed)
        {
            Asked = Show(unframed);
            return answer;
        }
    }

    // Arm blocks 1 and 2, block 3 on both paths.
    private static TerminalBranchPaths Paths(bool leavesBeforeTail = false) =>
        new(Set(1), Set(2), Set(3), [], [], false, false, leavesBeforeTail);

    private static FramedSide? Select(int[] required, int[] rooted, int slots = 1, int size = 16, bool leaves = false,
        Unframed? decider = null) => new FramedSideSelector(decider ?? new Unframed(true)).Select(
            Facts(Method(Sequence(), Block(1, Return())), [], required, rooted, Layout(size), Roots(slots)), Paths(leaves));

    [Theory]
    [InlineData(new[] { 1 }, new[] { 1 }, true, true)]
    [InlineData(new[] { 2 }, new[] { 2 }, false, true)]
    [InlineData(new[] { 1 }, new int[0], true, true)]
    [InlineData(new int[0], new[] { 2 }, false, true)]
    [InlineData(new[] { 1 }, new[] { 2 }, true, false)]
    [InlineData(new[] { 2 }, new[] { 1 }, false, false)]
    [InlineData(new[] { 1 }, new[] { 1, 2 }, true, false)]
    [InlineData(new[] { 1 }, new[] { 3 }, true, false)]
    public void MovesTheFramesToTheOneArmThatNeedsThem(int[] required, int[] rooted, bool first, bool defers) =>
        Assert.Equal(new FramedSide(first, defers), Select(required, rooted));

    [Theory]
    [InlineData(new[] { 1, 2 }, new int[0])]
    [InlineData(new[] { 3 }, new int[0])]
    [InlineData(new int[0], new int[0])]
    [InlineData(new int[0], new[] { 1, 2 })]
    public void KeepsFramesBothPathsNeedOrNeitherDoes(int[] required, int[] rooted) => Assert.Null(Select(required, rooted));

    [Fact]
    public void ARootFrameWithoutSlotsIsNotMoved()
    {
        Assert.Equal(new FramedSide(true, false), Select([1], [1], slots: 0));
        Assert.Null(Select([], [1], slots: 0));
        Assert.Null(Select([1], [], slots: 0, size: 0));
    }

    [Fact]
    public void BeforeATailOnlyARootFrameIsLeft()
    {
        Assert.Equal(new FramedSide(true, true), Select([], [1], size: 0, leaves: true));
        Assert.Null(Select([], [1], size: 16, leaves: true));
        Assert.Null(Select([1], [3], size: 0, leaves: true));
    }

    [Fact]
    public void WhereTheRootFrameStaysTheOtherPathsRootsAreAsked()
    {
        var refusing = new Unframed(false);
        var moving = new Unframed(false);

        Assert.Null(Select([1], [3], decider: refusing));
        Assert.Equal("2,3", refusing.Asked);
        Assert.NotNull(Select([1], [1], decider: moving));
        Assert.Null(moving.Asked);
    }

    [Fact]
    public void AsksOfTheFirstArmWhereTheSecondIsFramed()
    {
        var decider = new Unframed(true);

        Assert.Equal(new FramedSide(false, false), Select([2], [3], decider: decider));
        Assert.Equal("1,3", decider.Asked);
    }

    [Fact]
    public void RejectsAMissingDecider() => Assert.Throws<ArgumentNullException>(() => new FramedSideSelector(null!));
}
