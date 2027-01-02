// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// Which of a loop's instructions, from the entry jump's successor to the backward branch, an iteration that goes on may
// skip. The loop's entry jump is at 0 and its backward branch at 6; targets give each instruction's branch target, -1
// for none, and leaves the instructions that leave the loop.
public sealed class SkippableLoopInstructionFinderTests
{
    private static readonly RoslynLoop Loop = new(0, 1, 6);
    private static readonly bool[] NoHandlers = new bool[7];

    [Fact]
    public void AStraightLoopSkipsNothing() => Assert.Equal(new bool[6], Find([-1, -1, -1, -1, -1, -1, 1]));

    // The branch at 2 lands on 5: 3 and 4 are its arm.
    [Fact]
    public void AForwardBranchsArmMayBeSkipped() =>
        Assert.Equal([false, false, true, true, false, false], Find([-1, -1, 5, -1, -1, -1, 1]));

    // A branch out of the loop (to 9) ends the iteration, and one back (to 1) starts the next: neither has an arm.
    [Fact]
    public void BranchesOutOfTheLoopOrBackHaveNoArm() => Assert.Equal(new bool[6], Find([-1, -1, 9, 1, -1, -1, 1]));

    // The branch at 1 lands on 4 and the one at 2 on 5: 4 is still in the second's arm.
    [Fact]
    public void OverlappingArmsEndWhenBothLand() =>
        Assert.Equal([false, true, true, true, false, false], Find([-1, 4, 5, -1, -1, -1, 1]));

    // The branch at 1 lands on 4, which leaves the loop, so it ends the iteration as one out of the loop does: 2 and 3 run
    // on every iteration that goes on, and only 4 doesn't.
    [Fact]
    public void ABranchToCodeThatLeavesTheLoopHasNoArmButThatCodeMayBeSkipped() =>
        Assert.Equal([false, false, false, true, false, false],
            Find([-1, 4, -1, 5, 9, -1, 1], leaves: [false, false, false, true, false, false]));

    [Fact]
    public void AHandlersInstructionsMayBeSkipped() =>
        Assert.Equal([false, false, false, true, false, false],
            Find([-1, -1, -1, -1, -1, -1, 1], handlers: [false, false, false, false, true, false, false]));

    [Fact]
    public void MissingArgumentsFail()
    {
        Assert.Throws<ArgumentNullException>(() => new SkippableLoopInstructionFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new SkippableLoopInstructionFinder(new Exits([])).Find(null!, NoHandlers, Loop));
        Assert.Throws<ArgumentNullException>(() => new SkippableLoopInstructionFinder(new Exits([])).Find(Layout([]), null!, Loop));
    }

    private static bool[] Find(int[] targets, bool[]? handlers = null, bool[]? leaves = null) =>
        new SkippableLoopInstructionFinder(new Exits(leaves ?? new bool[6])).Find(Layout(targets), handlers ?? NoHandlers, Loop);

    private static MethodBranchLayout Layout(int[] targets) => new([], [], targets, [], new HashSet<int>(), [], [], []);

    private sealed class Exits(bool[] leaves) : ILoopExitFinder
    {
        public bool[] Find(MethodBranchLayout layout, RoslynLoop loop) => leaves;
    }
}
