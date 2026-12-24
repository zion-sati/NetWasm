// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// A run is anticipated when it runs first on every entry: in the test, before any landing, after only loads,
// constants, nops, duplicates and the runs already moved, in the entry jump's blocks. A store to a slot before it is
// fine only outside every block.
public sealed class AnticipatedReadProverTests
{
    private static readonly AnticipatedReadProver Prover = new();

    // 0 br 2, 1 nop (the body), 2.. the test, then the branch back.
    private static MethodBranchLayout Test(params (CilOperation Operation, CilOperand Operand)[] test) =>
        LayoutOf([To(CilOperation.Branch, 2), Op(CilOperation.Nop), .. test, To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return)]);

    [Fact]
    public void TheTestsFirstInstructionsAreAnticipatedAndTheBodysAreNot()
    {
        var layout = Test(Local(CilOperation.LoadArgument, 0), Op(CilOperation.Pop), Int(1));
        var loop = new RoslynLoop(0, 2, 5);

        Assert.True(Proves(layout, loop, 2));
        Assert.False(Proves(layout, loop, 1));
    }

    [Fact]
    public void LoadsConstantsNopsAndDuplicatesMayComeFirst()
    {
        var layout = Test(Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0), Local(CilOperation.LoadArgument, 0), Int(1),
            (CilOperation.LoadInt64, new CilOperand.ConstantI8(2)), (CilOperation.LoadFloat32, new CilOperand.ConstantF4(3)),
            (CilOperation.LoadFloat64, new CilOperand.ConstantF8(4)), Op(CilOperation.LoadNull), Op(CilOperation.Duplicate),
            Int(5));

        Assert.True(Proves(layout, new RoslynLoop(0, 2, 12), 11));
    }

    // An operation that may throw or run code before the run, unless a moved run is all it is.
    [Fact]
    public void AnythingElseBeforeTheRunKeepsItUnlessItWasMoved()
    {
        var layout = Test(Int(1), Int(2), Op(CilOperation.Add), Int(3));
        var loop = new RoslynLoop(0, 2, 6);

        Assert.False(Proves(layout, loop, 5));
        var progress = new AnticipationProgress(loop.Condition);
        progress.Move(2, 4);
        Assert.True(Prover.Proves(layout, loop, 5, progress));
    }

    [Fact]
    public void AStoreBeforeTheRunIsFineOnlyOutsideEveryBlock()
    {
        (CilOperation, CilOperand)[] code = [To(CilOperation.Branch, 2), Op(CilOperation.Nop), Int(1), Local(CilOperation.StoreLocal, 0),
            Int(2), Local(CilOperation.StoreArgument, 0), Int(3), To(CilOperation.BranchIfTrue, 1), To(CilOperation.Leave, 9),
            Op(CilOperation.EndFinally), Op(CilOperation.Return)];
        var loop = new RoslynLoop(0, 2, 7);

        Assert.True(Proves(LayoutOf(code), loop, 6));
        Assert.False(Proves(LayoutOf([Finally(0, 9, 9, 1)], code), loop, 6));
    }

    // Something lands between the test's start and the run: another path reaches the run without the test's start.
    [Fact]
    public void ALandingBeforeTheRunKeepsIt()
    {
        var layout = LayoutOf(To(CilOperation.Branch, 2), Op(CilOperation.Nop), Local(CilOperation.LoadLocal, 0),
            To(CilOperation.BranchIfTrue, 4), Int(1), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return));

        Assert.False(Proves(layout, new RoslynLoop(0, 2, 5), 4));
    }

    // A branch from the body into the test lands past the condition's first instruction: on that path the run comes
    // first, though only loads stand between the test's start and it.
    [Fact]
    public void ABranchFromTheBodyIntoTheTestKeepsTheRunsAfterIt()
    {
        var layout = LayoutOf(To(CilOperation.Branch, 3), Local(CilOperation.LoadLocal, 0), To(CilOperation.BranchIfTrue, 4),
            Local(CilOperation.LoadLocal, 1), Int(1), Op(CilOperation.Pop), Local(CilOperation.LoadLocal, 2),
            To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return));

        Assert.False(Proves(layout, new RoslynLoop(0, 3, 7), 4));
        Assert.True(Proves(layout, new RoslynLoop(0, 3, 7), 3));
    }

    // The run lies in a protected block the entry jump is not in: what it throws is caught elsewhere.
    [Fact]
    public void ARunInAnotherBlockIsNotAnticipated()
    {
        var layout = LayoutOf([Catch(3, 2, 6, 2)], To(CilOperation.Branch, 2), Op(CilOperation.Nop), Op(CilOperation.Nop),
            Int(1), To(CilOperation.Leave, 5), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Pop), To(CilOperation.Leave, 8),
            Op(CilOperation.Return));

        Assert.False(Proves(layout, new RoslynLoop(0, 2, 5), 3));
    }

    // A try that begins at the test: nothing lands between the test's start and the run, yet the run is in a block the
    // entry jump is not in.
    [Fact]
    public void ARunAtTheStartOfATryThatBeginsAtTheTestIsNotAnticipated()
    {
        var layout = LayoutOf([Catch(2, 2, 4, 2)], To(CilOperation.Branch, 2), Op(CilOperation.Nop), Int(1),
            To(CilOperation.Leave, 1), Op(CilOperation.Pop), To(CilOperation.Leave, 6), Op(CilOperation.Return));

        Assert.False(Proves(layout, new RoslynLoop(0, 2, 3), 2));
    }

    // A run moved after the test was read up to an instruction in it lets the reading go on past the run; one moved from
    // before what was read, or from the body, changes nothing.
    [Fact]
    public void TheTestIsReadOnceAndAMovedRunLetsTheReadingGoOn()
    {
        var layout = Test(Int(1), Int(2), Op(CilOperation.Add), Int(3), Op(CilOperation.Pop), Int(4));
        var loop = new RoslynLoop(0, 2, 8);
        var progress = new AnticipationProgress(loop.Condition);

        Assert.True(Prover.Proves(layout, loop, 3, progress));
        Assert.Equal(3, progress.Reached);
        Assert.False(Prover.Proves(layout, loop, 7, progress));
        Assert.Equal(4, progress.Reached);
        Assert.True(Prover.Proves(layout, loop, 3, progress));
        progress.Move(1, 1);
        Assert.Equal(4, progress.Reached);
        progress.Move(0, 4);
        Assert.Equal(4, progress.Reached);
        progress.Move(2, 4);
        Assert.Equal(5, progress.Reached);
        Assert.False(Prover.Proves(layout, loop, 7, progress));
        Assert.Equal(6, progress.Reached);
        progress.Move(6, 6);
        Assert.Equal(6, progress.Reached);
        Assert.True(Prover.Proves(layout, loop, 7, progress));
        Assert.Equal(7, progress.Reached);
    }

    // The body's region starts at the backward branch's target, so in a loop whose test passes on entry its first
    // instructions run first on the first iteration: the same rules hold from there, a run in the test is not in it,
    // and a landing in the body ends it.
    [Fact]
    public void TheBodysFirstInstructionsAreAnticipatedFromTheBodysStart()
    {
        // 0 br 5, 1 ldarg.0, 2 ldc 1, 3 add, 4 ldc 2, 5.. the test, 6 brtrue 1, 7 ret.
        var layout = LayoutOf(To(CilOperation.Branch, 5), Local(CilOperation.LoadArgument, 0), Int(1), Op(CilOperation.Add), Int(2),
            Int(3), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return));
        var loop = new RoslynLoop(0, 5, 6);

        Assert.True(Prover.Proves(layout, loop, 1, new AnticipationProgress(loop.Jump + 1)));
        Assert.True(Prover.Proves(layout, loop, 3, new AnticipationProgress(loop.Jump + 1)));
        Assert.False(Prover.Proves(layout, loop, 4, new AnticipationProgress(loop.Jump + 1)));
        Assert.False(Prover.Proves(layout, loop, 5, new AnticipationProgress(loop.Jump + 1)));
        // 0 br 6, 1 ldarg.0, 2 brtrue 4, 3 nop, 4 ldc 1 (a landing), 5 pop, 6.. the test, 7 brtrue 1, 8 ret.
        var branching = LayoutOf(To(CilOperation.Branch, 6), Local(CilOperation.LoadArgument, 0), To(CilOperation.BranchIfTrue, 4),
            Op(CilOperation.Nop), Int(1), Op(CilOperation.Pop), Int(3), To(CilOperation.BranchIfTrue, 1), Op(CilOperation.Return));
        Assert.False(Prover.Proves(branching, new RoslynLoop(0, 6, 7), 4, new AnticipationProgress(1)));
    }

    private static bool Proves(MethodBranchLayout layout, RoslynLoop loop, int start) =>
        Prover.Proves(layout, loop, start, new AnticipationProgress(loop.Condition));

    private static CilExceptionRegion Finally(int tryOffset, int tryLength, int handlerOffset, int handlerLength) =>
        new(CilExceptionRegionKind.Finally, tryOffset, tryLength, handlerOffset, handlerLength, null, null);
}
