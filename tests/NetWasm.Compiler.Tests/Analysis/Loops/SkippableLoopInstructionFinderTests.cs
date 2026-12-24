// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// Which of a loop's instructions, from the entry jump's successor to the backward branch, an iteration that goes on may
// skip. The loop's entry jump is at 0 and its backward branch at 6; targets give each instruction's branch target, -1
// for none.
public sealed class SkippableLoopInstructionFinderTests
{
    private static readonly bool[] NoHandlers = new bool[7];

    [Fact]
    public void AStraightLoopSkipsNothing() =>
        Assert.Equal(new bool[6], new SkippableLoopInstructionFinder().Find([-1, -1, -1, -1, -1, -1, 1], NoHandlers, 0, 6));

    // The branch at 2 lands on 5: 3 and 4 are its arm.
    [Fact]
    public void AForwardBranchsArmMayBeSkipped() =>
        Assert.Equal([false, false, true, true, false, false],
            new SkippableLoopInstructionFinder().Find([-1, -1, 5, -1, -1, -1, 1], NoHandlers, 0, 6));

    // A branch out of the loop (to 9) ends the iteration, and one back (to 1) starts the next: neither has an arm.
    [Fact]
    public void BranchesOutOfTheLoopOrBackHaveNoArm() =>
        Assert.Equal(new bool[6], new SkippableLoopInstructionFinder().Find([-1, -1, 9, 1, -1, -1, 1], NoHandlers, 0, 6));

    // The branch at 1 lands on 4 and the one at 2 on 5: 4 is still in the second's arm.
    [Fact]
    public void OverlappingArmsEndWhenBothLand() =>
        Assert.Equal([false, true, true, true, false, false],
            new SkippableLoopInstructionFinder().Find([-1, 4, 5, -1, -1, -1, 1], NoHandlers, 0, 6));

    [Fact]
    public void AHandlersInstructionsMayBeSkipped() =>
        Assert.Equal([false, false, false, true, false, false],
            new SkippableLoopInstructionFinder().Find([-1, -1, -1, -1, -1, -1, 1], [false, false, false, false, true, false, false], 0, 6));

    [Fact]
    public void MissingArraysFail()
    {
        Assert.Throws<ArgumentNullException>(() => new SkippableLoopInstructionFinder().Find(null!, NoHandlers, 0, 6));
        Assert.Throws<ArgumentNullException>(() => new SkippableLoopInstructionFinder().Find([-1], null!, 0, 6));
    }
}
