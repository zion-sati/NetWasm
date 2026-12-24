// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// The innermost loops a prologue can precede: entered at the head the instruction before falls into, or at the
// condition the jump before the head reaches, with every other way in a jump to that condition.
public sealed class InnermostLoopFinderTests
{
    private static readonly InnermostLoopFinder Finder = new();

    // for (; i < 10; i++) { } as C# compiles it: the jump at 0 enters at the condition (5), the backward branch is at 8.
    private static (CilOperation, CilOperand)[] ForLoop(params (CilOperation, CilOperand)[] after) =>
    [
        To(CilOperation.Branch, 5), Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), Int(1), Op(CilOperation.Add),
        Local(CilOperation.LoadLocal, 0), Int(10), Op(CilOperation.Pop), To(CilOperation.BranchIfLessThanSigned, 1), .. after,
        Op(CilOperation.Return),
    ];

    [Fact]
    public void ForLoopIsEnteredAtItsCondition()
    {
        var loop = Assert.Single(Finder.Find(LayoutOf(ForLoop())));

        Assert.Equal((1, 8, 5), (loop.Head, loop.Back, loop.Entry));
        Assert.Empty(loop.Redirects);
    }

    [Fact]
    public void DoWhileIsEnteredAtItsHead()
    {
        var loop = Assert.Single(Finder.Find(LayoutOf(
            Op(CilOperation.Nop), Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 1),
            Op(CilOperation.Return))));

        Assert.Equal((1, 3, 1), (loop.Head, loop.Back, loop.Entry));
        Assert.Empty(loop.Redirects);
    }

    [Fact]
    public void OtherJumpsToTheConditionAreRedirected()
    {
        // 10 and 11 jump back to the condition from after the loop; 9 leaves it.
        var loop = Assert.Single(Finder.Find(LayoutOf(ForLoop(
            To(CilOperation.Branch, 12), To(CilOperation.Branch, 5), To(CilOperation.BranchIfTrue, 5), Op(CilOperation.Nop)))));

        Assert.Equal([10, 11], loop.Redirects);
    }

    [Fact]
    public void BranchesInsideThatGoForwardOrLeaveKeepTheLoop()
    {
        var loop = Assert.Single(Finder.Find(LayoutOf(
            To(CilOperation.Branch, 5), To(CilOperation.BranchIfTrue, 3), To(CilOperation.BranchIfFalse, 9), Op(CilOperation.Nop),
            Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), Int(10), Op(CilOperation.Pop), To(CilOperation.BranchIfLessThanSigned, 1),
            Op(CilOperation.Return))));

        Assert.Equal((1, 8, 5), (loop.Head, loop.Back, loop.Entry));
    }

    [Fact]
    public void LoopsComeInTheOrderOfTheirBackwardBranches()
    {
        var loops = Finder.Find(LayoutOf(
            Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 1),
            Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 4), Op(CilOperation.Return)));

        Assert.Equal([(1, 2), (4, 5)], loops.Select(static loop => (loop.Head, loop.Back)));
    }

    [Fact]
    public void OnlyTheInnerLoopOfANestIsInnermost()
    {
        // The inner loop is 2 to 4; the outer one, 1 to 6, holds its backward branch.
        var loop = Assert.Single(Finder.Find(LayoutOf(
            Op(CilOperation.Nop), Op(CilOperation.Nop), Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0),
            To(CilOperation.BranchIfTrue, 2), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return))));

        Assert.Equal((2, 4), (loop.Head, loop.Back));
    }

    public static TheoryData<string> NotInnermostOrEnteredElsewhere() =>
    [
        "an unconditional backward branch", "a forward branch", "a branch to itself", "a head at the first instruction",
        "a jump before the head past the loop", "a jump before the head to the head", "a branch back to the head from inside",
        "a branch back into the body from inside", "a branch from outside into the body", "a branch from after into the body",
        "a branch from outside to the head of a do-while", "a branch to the head of a loop entered at its condition",
    ];

    [Theory]
    [MemberData(nameof(NotInnermostOrEnteredElsewhere))]
    public void ShapeHasNoLoop(string shape)
    {
        (CilOperation, CilOperand)[] code = shape switch
        {
            "an unconditional backward branch" => [Op(CilOperation.Nop), Op(CilOperation.Nop), To(CilOperation.Branch, 1), Op(CilOperation.Return)],
            "a forward branch" => [Op(CilOperation.Nop), To(CilOperation.BranchIfTrue, 3), Op(CilOperation.Nop), Op(CilOperation.Return)],
            "a branch to itself" => [Op(CilOperation.Nop), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return)],
            "a head at the first instruction" => [Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 0), Op(CilOperation.Return)],
            "a jump before the head past the loop" => ForLoop() is var code1 ? [To(CilOperation.Branch, 9), .. code1[1..]] : [],
            "a jump before the head to the head" => ForLoop() is var code2 ? [To(CilOperation.Branch, 1), .. code2[1..]] : [],
            "a branch back to the head from inside" => ForLoop() is var code3 ? [.. code3[..3], To(CilOperation.BranchIfTrue, 1), .. code3[4..]] : [],
            "a branch back into the body from inside" => ForLoop() is var code4 ? [.. code4[..6], To(CilOperation.BranchIfTrue, 2), .. code4[7..]] : [],
            "a branch from outside into the body" =>
                [Op(CilOperation.Nop), To(CilOperation.BranchIfTrue, 6), To(CilOperation.Branch, 7), Op(CilOperation.Nop), Op(CilOperation.Nop),
                    Op(CilOperation.Nop), Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 3), Op(CilOperation.Return)],
            "a branch from after into the body" => ForLoop(To(CilOperation.Branch, 3)),
            "a branch from outside to the head of a do-while" =>
                [To(CilOperation.BranchIfTrue, 2), Op(CilOperation.Nop), Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0),
                    To(CilOperation.BranchIfTrue, 2), Op(CilOperation.Return)],
            _ => ForLoop(To(CilOperation.Branch, 1)),
        };

        Assert.Empty(Finder.Find(LayoutOf(code)));
    }

    [Fact]
    public void LayoutIsRequired() => Assert.Throws<ArgumentNullException>(() => Finder.Find(null!));
}
