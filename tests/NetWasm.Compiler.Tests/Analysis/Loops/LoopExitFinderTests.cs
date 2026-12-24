// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// An instruction exits its loop when every path from it returns, throws or leaves the loop, in the entry jump's
// blocks; a branch back, a fall into the test, a leave, an endfinally and anything in another block never do.
public sealed class LoopExitFinderTests
{
    private static readonly LoopExitFinder Finder = new();

    [Fact]
    public void AnArmThatThrowsExitsAndTheRestDoNot()
    {
        var layout = LayoutOf(To(CilOperation.Branch, 8), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfFalse, 5),
            Int(1), To(CilOperation.Branch, 7), Op(CilOperation.LoadNull), Op(CilOperation.Throw), Op(CilOperation.Nop),
            Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return));

        Assert.Equal([false, false, false, false, true, true, false, false, false], Finder.Find(layout, new RoslynLoop(0, 8, 9)));
    }

    [Fact]
    public void BranchesOutOfTheLoopAndReturnsExitButABranchBackDoesNot()
    {
        var layout = LayoutOf(To(CilOperation.Branch, 6), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 8),
            Op(CilOperation.Return), To(CilOperation.Branch, 9), To(CilOperation.Branch, 1), Local(CilOperation.LoadLocal, 0),
            To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return), Op(CilOperation.Return));

        Assert.Equal([true, true, true, true, false, false, false], Finder.Find(layout, new RoslynLoop(0, 6, 7)));
    }

    // One arm of a conditional that stays in the loop keeps the conditional in.
    [Fact]
    public void AConditionalExitsOnlyWhenBothArmsDo()
    {
        var layout = LayoutOf(To(CilOperation.Branch, 4), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 7),
            Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return),
            Op(CilOperation.Return));

        Assert.Equal([false, false, false, false, false], Finder.Find(layout, new RoslynLoop(0, 4, 5)));
    }

    [Fact]
    public void ALeaveAnEndfinallyAndAnotherBlocksInstructionsNeverExit()
    {
        var layout = LayoutOf([Catch(1, 2, 3, 2)], To(CilOperation.Branch, 7), Op(CilOperation.Nop), To(CilOperation.Leave, 6),
            Op(CilOperation.LoadNull), Op(CilOperation.Throw), Op(CilOperation.EndFinally), To(CilOperation.Leave, 9),
            Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return));

        Assert.Equal([false, false, false, false, false, false, false, false], Finder.Find(layout, new RoslynLoop(0, 7, 8)));
    }

    // Inside the loop's own protected block, a leave out of it still never exits, though what follows it throws.
    [Fact]
    public void ALeaveInTheEntryJumpsBlockNeverExits()
    {
        var layout = LayoutOf([Catch(0, 8, 8, 2)], To(CilOperation.Branch, 5), Op(CilOperation.Nop), To(CilOperation.Leave, 10),
            Op(CilOperation.LoadNull), Op(CilOperation.Throw), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 1),
            To(CilOperation.Leave, 10), Op(CilOperation.Pop), To(CilOperation.Leave, 10), Op(CilOperation.Return));

        Assert.Equal([false, false, true, true, false, false], Finder.Find(layout, new RoslynLoop(0, 5, 6)));
    }

    [Theory]
    [InlineData(CilOperation.EndFilter)]
    [InlineData(CilOperation.Rethrow)]
    public void AnEndfilterAndARethrowNeverExit(CilOperation operation)
    {
        var layout = LayoutOf(To(CilOperation.Branch, 2), Op(operation), Local(CilOperation.LoadLocal, 0),
            To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return));

        Assert.Equal([false, false, false], Finder.Find(layout, new RoslynLoop(0, 2, 3)));
    }
}
