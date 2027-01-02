// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// A Roslyn loop is a jump to its test, the body, and the test ending in the first branch back to the body; the jump
// must be its only way in, and nothing in the test may return or leave before that branch. An instruction is in
// at most MaximumEnclosingLoops of the loops found, the innermost first, and the loops come in the order of their jumps.
public sealed class RoslynLoopFinderTests
{
    private static readonly RoslynLoopFinder Finder = new();

    [Fact]
    public void FindsTheLoopFromItsEntryJump() =>
        Assert.Equal([new RoslynLoop(2, 5, 7)], Finder.Find(LayoutOf(Int(0), Local(CilOperation.StoreLocal, 0),
            To(CilOperation.Branch, 5), Op(CilOperation.Nop), Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), Int(10),
            To(CilOperation.BranchIfLessThanSigned, 3), Op(CilOperation.Return))));

    // A jump to the next instruction or back is no entry jump, and one that nothing branches back after is no loop.
    [Fact]
    public void AJumpNothingBranchesBackAfterIsNoLoop()
    {
        Assert.Empty(Finder.Find(LayoutOf(To(CilOperation.Branch, 1), Op(CilOperation.Return))));
        Assert.Empty(Finder.Find(LayoutOf(Op(CilOperation.Nop), To(CilOperation.Branch, 0))));
        Assert.Empty(Finder.Find(LayoutOf(To(CilOperation.Branch, 2), Op(CilOperation.Nop), Op(CilOperation.Return))));
        // The only branch back to the body comes before the jump's target.
        Assert.Empty(Finder.Find(LayoutOf(To(CilOperation.Branch, 4), Op(CilOperation.Nop), To(CilOperation.Branch, 1),
            Op(CilOperation.Nop), Op(CilOperation.Return))));
    }

    [Fact]
    public void AReturnBeforeTheBranchBackEndsTheSearch() =>
        Assert.Empty(Finder.Find(LayoutOf(To(CilOperation.Branch, 2), Op(CilOperation.Nop), Op(CilOperation.Return), To(CilOperation.Branch, 1))));

    // br test; body: nop; test: ldloc 0; brtrue go; ldnull; throw; go: br body: an enumerator's MoveNext, inlined, throws
    // when the list changed and goes on otherwise.
    [Fact]
    public void AThrowOneWayThroughTheTestIsPartOfTheLoop() =>
        Assert.Equal([new RoslynLoop(0, 2, 6)], Finder.Find(LayoutOf(To(CilOperation.Branch, 2), Op(CilOperation.Nop),
            Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 6), Op(CilOperation.LoadNull), Op(CilOperation.Throw),
            To(CilOperation.Branch, 1), Op(CilOperation.Return))));

    [Fact]
    public void ALeaveBeforeTheBranchBackEndsTheSearchButOneThatIsTheBranchBackEndsTheLoop()
    {
        Assert.Empty(Finder.Find(LayoutOf(To(CilOperation.Branch, 2), Op(CilOperation.Nop), To(CilOperation.Leave, 5),
            To(CilOperation.Branch, 1), Op(CilOperation.Return), Op(CilOperation.Return))));
        Assert.Equal([new RoslynLoop(0, 2, 2)],
            Finder.Find(LayoutOf(To(CilOperation.Branch, 2), Op(CilOperation.Nop), To(CilOperation.Leave, 1))));
    }

    // A branch from before the jump into the body is a second way in.
    [Fact]
    public void ALoopEnteredElsewhereIsNoLoop() =>
        Assert.Empty(Finder.Find(LayoutOf(Int(0), To(CilOperation.BranchIfTrue, 4), To(CilOperation.Branch, 5),
            Op(CilOperation.Nop), Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), Int(10),
            To(CilOperation.BranchIfLessThanSigned, 3), Op(CilOperation.Return))));

    // A branch from after the branch back into the body is a second way in too: br test; body: nop; test: ldloc 0;
    // ldc 10; blt body; ldc 0; brtrue body; ret.
    [Fact]
    public void ALoopEnteredFromAfterItsEndIsNoLoop() =>
        Assert.Empty(Finder.Find(LayoutOf(To(CilOperation.Branch, 2), Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0),
            Int(10), To(CilOperation.BranchIfLessThanSigned, 1), Int(0), To(CilOperation.BranchIfTrue, 1),
            Op(CilOperation.Return))));

    // An outer loop's jump comes first though its inner loop is shorter, and loops side by side come in order; past the
    // budget, which takes the shortest first, too.
    [Fact]
    public void LoopsComeInTheOrderOfTheirJumps()
    {
        var nest = Nests(2);
        Assert.Equal([new RoslynLoop(0, 6, 8), new RoslynLoop(1, 3, 5)], Finder.Find(LayoutOf(nest)));
        Assert.Equal([0, 1, 9, 10], Finder.Find(LayoutOf(Nests(2, 2))).Select(static loop => loop.Jump));
        var deepest = RoslynLoopFinder.MaximumEnclosingLoops;
        Assert.Equal(Enumerable.Range(1, deepest),
            Finder.Find(LayoutOf(Nests(deepest + 1))).Select(static loop => loop.Jump));
    }

    // The innermost loops of a nest too deep keep it; the outermost one goes, and a nest beside it keeps its own budget.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void AnInstructionIsInAtMostTheMaximumOfLoops(int nests)
    {
        var deepest = RoslynLoopFinder.MaximumEnclosingLoops;
        Assert.Equal(deepest * nests, Finder.Find(LayoutOf(Nests([.. Enumerable.Repeat(deepest, nests)]))).Count);

        var loops = Finder.Find(LayoutOf(Nests([.. Enumerable.Repeat(deepest + 1, nests)])));
        Assert.Equal(deepest * nests, loops.Count);
        Assert.DoesNotContain(loops, static loop => loop.Jump == 0);
    }

    // Past the budget's count of loops, a loop entered elsewhere is still no loop.
    [Fact]
    public void ALoopEnteredElsewhereIsNoLoopAmongManyLoops()
    {
        var deepest = RoslynLoopFinder.MaximumEnclosingLoops;
        var code = new List<(CilOperation, CilOperand)>(Nests(deepest)[..^1]);
        var origin = code.Count;
        // ldc 0; brtrue body2; br test; body1: nop; body2: nop; test: ldloc 0; ldc 10; blt body1; ret.
        code.AddRange([Int(0), To(CilOperation.BranchIfTrue, origin + 4), To(CilOperation.Branch, origin + 5),
            Op(CilOperation.Nop), Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), Int(10),
            To(CilOperation.BranchIfLessThanSigned, origin + 3), Op(CilOperation.Return)]);

        var loops = Finder.Find(LayoutOf([.. code]));
        Assert.Equal(deepest, loops.Count);
        Assert.DoesNotContain(loops, loop => loop.Jump == origin + 2);
    }

    // A loop around two nests at the budget is a level too many for both.
    [Fact]
    public void ALoopAroundFullNestsIsLeftOut()
    {
        var deepest = RoslynLoopFinder.MaximumEnclosingLoops;
        var inner = Nests(deepest, deepest);
        // br test; inner nests; test: ldc 1; brtrue 1; ret.
        var outer = new List<(CilOperation, CilOperand)> { To(CilOperation.Branch, inner.Length) };
        outer.AddRange(inner[..^1].Select(Shift));
        outer.AddRange([Int(1), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return)]);

        var loops = Finder.Find(LayoutOf([.. outer]));
        Assert.Equal(2 * deepest, loops.Count);
        Assert.DoesNotContain(loops, static loop => loop.Jump == 0);
    }

    // Crossing ranges: a range's count holds what was added over a larger range around it, and adding over part of a
    // range keeps what the whole range had.
    [Fact]
    public void TheDepthTreeCountsCrossingRanges()
    {
        var depths = new RoslynLoopFinder.Depths(8);
        depths.Enter(2, 5);
        depths.Enter(0, 3);
        Assert.Equal(1, depths.Deepest(0, 1));
        Assert.Equal(2, depths.Deepest(2, 3));
        Assert.Equal(2, depths.Deepest(3, 6));
        Assert.Equal(1, depths.Deepest(4, 4));
        Assert.Equal(0, depths.Deepest(6, 7));

        var nested = new RoslynLoopFinder.Depths(8);
        nested.Enter(0, 3);
        nested.Enter(1, 2);
        Assert.Equal(2, nested.Deepest(0, 3));
        Assert.Equal(2, nested.Deepest(0, 7));
    }

    // Nests side by side, each of the given depth, then ret: a nest of depth d is d jumps, a nop, and d tests of
    // `ldc 1; brtrue <body>`, innermost first.
    private static (CilOperation, CilOperand)[] Nests(params int[] depths)
    {
        var code = new List<(CilOperation, CilOperand)>();
        foreach (var depth in depths)
        {
            var origin = code.Count;
            for (var level = 0; level < depth; level++)
            {
                code.Add(To(CilOperation.Branch, origin + depth + 1 + (depth - 1 - level) * 3));
            }
            code.Add(Op(CilOperation.Nop));
            for (var level = depth - 1; level >= 0; level--)
            {
                code.AddRange([Int(1), Op(CilOperation.Nop), To(CilOperation.BranchIfTrue, origin + level + 1)]);
            }
        }
        code.Add(Op(CilOperation.Return));
        return [.. code];
    }

    private static (CilOperation, CilOperand) Shift((CilOperation Operation, CilOperand Operand) instruction) =>
        instruction.Operand is CilOperand.BranchTarget { Offset: var target }
            ? (instruction.Operation, new CilOperand.BranchTarget(target + 1))
            : instruction;
}
