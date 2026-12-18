// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmLoopBranchLayoutTests
{
    // (i32) -> (), (i32) -> (i32), () -> (i32, i64)
    private static readonly (byte[], byte[])[] Types = [([I32], []), ([I32], [I32]), ([], [I32, I64])];
    private static readonly byte[] NoLocals = [0x00];
    private static readonly byte[] OneI32Local = [0x01, 0x01, I32];

    // local 1 += 1, local 1 += 2, and the test local 1 < local 0.
    private static readonly byte[] ThenArm = Code(Get(1), Const(1), Op(I32Add), Set(1));
    private static readonly byte[] ElseArm = Code(Get(1), Const(2), Op(I32Add), Set(1));
    private static readonly byte[] Test = Code(Get(1), Get(0), Op(I32LtS));

    [Fact]
    public void AConditionalExitBecomesAnIfArmThatOnlyItEnters()
    {
        var result = LayOut(new(0, NoLocals, Code(
            Op(Block, Empty, Loop, Empty), Get(0), Op(BrIf, 1),
            Get(0), Const(1), Op(I32Sub), Set(0), Op(Br, 0, End, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1), result.Counts);
        Assert.Equal(Body(NoLocals,
            Op(Block, Empty, Loop, Empty), Get(0), Op(If, Empty, Br, 2, End),
            Get(0), Const(1), Op(I32Sub), Set(0), Op(Br, 0, End, End)), Single(result));
    }

    // The value a br_if carries reaches its target through a new local and stays on the stack for the code after it,
    // with the condition in another new local.
    [Fact]
    public void AnExitCarryingAValuePassesItThroughLocals()
    {
        var result = LayOut(new(1, NoLocals, Code(
            Op(Block, I32, Loop, Empty), Const(7), Get(0), Op(BrIf, 1, Drop),
            Get(0), Const(1), Op(I32Sub), Set(0), Op(Br, 0, End, Unreachable, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(ValueExits: 1), result.Counts);
        Assert.Equal(Body([0x01, 0x02, I32],
            Op(Block, I32, Loop, Empty), Const(7), Get(0),
            Set(1), Tee(2), Get(1), Op(If, Empty), Get(2), Op(Br, 2, End), Op(Drop),
            Get(0), Const(1), Op(I32Sub), Set(0), Op(Br, 0, End, Unreachable, End)), Single(result));
    }

    // A build that merges similar functions passes typed references: an exit carrying one passes it through a local of
    // its type, written with its heap type, a type index of two bytes or an abstract one below zero.
    [Theory]
    [InlineData(new byte[] { 0xC0, 0x00 })]
    [InlineData(new byte[] { FuncRef })]
    public void AnExitCarryingATypedReferencePassesItThroughALocalOfItsType(byte[] heapType)
    {
        byte[] reference = [0x63, .. heapType];
        var result = LayOut(new(0, [0x01, 0x01, .. reference], Code(
            Op(Block), reference, Op(Loop, Empty), Get(1), Get(0), Op(BrIf, 1, Drop),
            Get(0), Const(1), Op(I32Sub), Set(0), Op(Br, 0, End, Unreachable, End, Drop))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(ValueExits: 1), result.Counts);
        Assert.Equal(Body([0x03, 0x01, .. reference, 0x01, I32, 0x01, .. reference],
            Op(Block), reference, Op(Loop, Empty), Get(1), Get(0),
            Set(2), Tee(3), Get(2), Op(If, Empty), Get(3), Op(Br, 2, End), Op(Drop),
            Get(0), Const(1), Op(I32Sub), Set(0), Op(Br, 0, End, Unreachable, End, Drop)), Single(result));
    }

    // A block typed by a function type carries each of its results through a local of its type, in order.
    [Fact]
    public void AnExitCarryingSeveralValuesPassesEachThroughALocalOfItsType()
    {
        var result = LayOut(new(0, NoLocals, Code(
            Op(Block, 0x02, Loop, Empty), Const(1), Op(I64Const, 2), Get(0), Op(BrIf, 1, Drop, Drop, Br, 0, End),
            Op(Unreachable, End, Drop, Drop))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(ValueExits: 1), result.Counts);
        Assert.Equal(Body([0x02, 0x02, I32, 0x01, I64],
            Op(Block, 0x02, Loop, Empty), Const(1), Op(I64Const, 2), Get(0),
            Set(1), Set(3), Set(2), Get(2), Get(3), Get(1), Op(If, Empty), Get(2), Get(3), Op(Br, 2, End),
            Op(Drop, Drop, Br, 0, End), Op(Unreachable, End, Drop, Drop)), Single(result));
    }

    // Exits of one function share the condition local and the locals of each value type.
    [Fact]
    public void ExitsShareTheirLocals()
    {
        var result = LayOut(new(1, OneI32Local, Code(
            Op(Block, I32, Loop, Empty), Const(7), Get(0), Op(BrIf, 1, Drop), Const(8), Get(1), Op(BrIf, 1, Drop),
            Op(Br, 0, End, Unreachable, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(ValueExits: 2), result.Counts);
        Assert.Equal(Body([0x02, 0x01, I32, 0x02, I32],
            Op(Block, I32, Loop, Empty),
            Const(7), Get(0), Set(2), Tee(3), Get(2), Op(If, Empty), Get(3), Op(Br, 2, End), Op(Drop),
            Const(8), Get(1), Set(2), Tee(3), Get(2), Op(If, Empty), Get(3), Op(Br, 2, End), Op(Drop),
            Op(Br, 0, End, Unreachable, End)), Single(result));
    }

    // A try_table, and a legacy try that a delegate ends, are blocks like any other.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExceptionHandlingBlocksCountAsBlocks(bool tryTable)
    {
        // try_table with no catches, or try ... delegate 0.
        byte[] handled = tryTable ? Op(0x1F, Empty, 0x00, Nop, End) : Op(0x06, Empty, Nop, 0x18, 0x00);
        var result = LayOut(new(0, NoLocals, Code(Op(Loop, Empty), handled, Get(0), Op(BrIf, 1, Br, 0, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1), result.Counts);
        Assert.Equal(Body(NoLocals, Op(Loop, Empty), handled, Get(0), Op(If, Empty, Br, 2, End), Op(Br, 0, End)),
            Single(result));
    }

    // From inside a block within the loop, the exit's label counts the new if too.
    [Fact]
    public void AnExitFromABlockInsideTheLoopBranchesOneLabelFurther()
    {
        var result = LayOut(new(0, NoLocals, Code(
            Op(Block, Empty, Loop, Empty, Block, Empty), Get(0), Op(BrIf, 2, End, Br, 0, End, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1), result.Counts);
        Assert.Equal(Body(NoLocals,
            Op(Block, Empty, Loop, Empty, Block, Empty), Get(0), Op(If, Empty, Br, 3, End),
            Op(End, Br, 0, End, End)), Single(result));
    }

    // A br_if from an inner loop to the outer loop's head leaves the inner loop; the inner loop's own back edge stays.
    [Fact]
    public void ABranchFromAnInnerLoopToTheOuterLoopIsAnExit()
    {
        var result = LayOut(new(0, NoLocals, Code(
            Op(Loop, Empty, Loop, Empty), Get(0), Op(BrIf, 1), Get(0), Op(BrIf, 0, End, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1), result.Counts);
        Assert.Equal(Body(NoLocals,
            Op(Loop, Empty, Loop, Empty), Get(0), Op(If, Empty, Br, 2, End), Get(0), Op(BrIf, 0, End, End)),
            Single(result));
    }

    [Fact]
    public void AnExitToTheFunctionBranchesToTheFunction()
    {
        var result = LayOut(new(0, NoLocals, Code(Op(Loop, Empty), Get(0), Op(BrIf, 1, Br, 0, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1), result.Counts);
        Assert.Equal(Body(NoLocals, Op(Loop, Empty), Get(0), Op(If, Empty, Br, 2, End), Op(Br, 0, End)),
            Single(result));
    }

    // An exit whose target can only trap stays a br_if: from where the branch lands, straight-line code and calls run
    // into unreachable. A module whose exits all trap is returned as it is.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AnExitToCodeThatCanOnlyTrapStays(int shape)
    {
        var trap = shape switch
        {
            // A throw helper's shape: its argument, the call, unreachable.
            0 => Code(Const(5), Op(Call, 0, Unreachable)),
            1 => Op(Unreachable),
            2 => Code(Op(Nop), Get(0), Op(Drop, Unreachable)),
            _ => Code(Get(0), Op(CallIndirect, 0, 0, Unreachable)),
        };
        var module = Module(Types, [new(0, NoLocals, Code(
            Op(Block, Empty, Loop, Empty), Get(0), Op(BrIf, 1), Get(0), Op(BrIf, 1),
            Get(0), Const(1), Op(I32Sub), Set(0), Op(Br, 0, End, End), trap))]);

        var result = new WasmLoopBranchLayout().LayOut(module);

        Assert.Equal(new WasmLoopBranchLayoutCounts(TrapExits: 2), result.Counts);
        Assert.Same(module, result.Module);
    }

    // A loop's failed checks, folded by the compiler into one block per exception kind around the whole body, branch to
    // blocks that end in their kind's throw call: both exits stay, past the body's return and the other kind's block,
    // while an exit to code that returns becomes an if arm.
    [Fact]
    public void ExitsToFoldedThrowBlocksStay()
    {
        byte[] Function(byte[] exit) => Code(
            Op(Block, Empty, Block, Empty, Block, Empty, Loop, Empty), Get(0), Op(BrIf, 2), Get(0), Op(BrIf, 3),
            Get(0), exit, Get(0), Const(1), Op(I32Sub), Set(0), Op(Br, 0, End, End),
            Op(Return, End, Call, 2, Unreachable, End, Call, 1, Unreachable));
        var module = Module([([I32], []), ([], [])],
        [
            new(0, NoLocals, Function(Op(BrIf, 1))),
            new(1, NoLocals, Op(Unreachable)),
            new(1, NoLocals, Op(Unreachable)),
        ]);

        var result = new WasmLoopBranchLayout().LayOut(module);

        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1, TrapExits: 2), result.Counts);
        Assert.Equal(Body(NoLocals, Function(Op(If, Empty, Br, 2, End))), Bodies(result.Module)[0]);
    }

    [Fact]
    public void AnExitCarryingAValueToATrapStays()
    {
        var module = Module(Types, [new(0, NoLocals, Code(
            Op(Block, I32, Loop, Empty), Const(7), Get(0), Op(BrIf, 1, Drop, Br, 0, End, Unreachable, End),
            Op(Call, 0, Unreachable)))]);

        var result = new WasmLoopBranchLayout().LayOut(module);

        Assert.Equal(new WasmLoopBranchLayoutCounts(TrapExits: 1), result.Counts);
        Assert.Same(module, result.Module);
    }

    // The code where a branch lands reaches the trap past the ends of the blocks around it.
    [Fact]
    public void ATrapPastTheEndsOfEnclosingBlocksCounts()
    {
        var module = Module(Types, [new(0, NoLocals, Code(
            Op(Block, Empty, Block, Empty, Loop, Empty), Get(0), Op(BrIf, 1), Get(0), Op(BrIf, 2),
            Op(Br, 0, End, End, Nop, End, Unreachable)))]);

        var result = new WasmLoopBranchLayout().LayOut(module);

        Assert.Equal(new WasmLoopBranchLayoutCounts(TrapExits: 2), result.Counts);
        Assert.Same(module, result.Module);
    }

    // Blocks inside the loop, exception handling ones included, end before the branch's target does: of the two
    // blocks around the loop, only the inner one's continuation traps.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void BlocksInsideTheLoopEndBeforeTheTarget(int shape)
    {
        // A block, a try_table with no catches, or try ... delegate 0.
        byte[] inner = shape switch
        {
            0 => Op(Block, Empty, Nop, End),
            1 => Op(TryTable, Empty, 0x00, Nop, End),
            _ => Op(0x06, Empty, Nop, DelegateOp, 0x00),
        };
        var result = LayOut(new(0, NoLocals, Code(
            Op(Block, Empty, Block, Empty, Loop, Empty), inner, Get(0), Op(BrIf, 1), Get(0), Op(BrIf, 2),
            Op(Br, 0, End, End, Unreachable, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1, TrapExits: 1), result.Counts);
        Assert.Equal(Body(NoLocals,
            Op(Block, Empty, Block, Empty, Loop, Empty), inner, Get(0), Op(BrIf, 1), Get(0), Op(If, Empty, Br, 3, End),
            Op(Br, 0, End, End, Unreachable, End)), Single(result));
    }

    // Code that can go on is no trap: a branch, a return, a loop or an if before the unreachable, or straight-line code
    // that reaches the function's end.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void AnExitToCodeThatCanGoOnIsLaidOut(int shape)
    {
        var after = shape switch
        {
            0 => Code(Get(0), Op(BrIf, 0, Unreachable)),
            1 => Op(Return, Unreachable),
            2 => Op(Loop, Empty, Unreachable, End),
            3 => Code(Get(0), Op(If, Empty, End, Unreachable)),
            _ => Code(Get(0), Op(Drop)),
        };
        var result = LayOut(new(0, NoLocals, Code(
            Op(Block, Empty, Loop, Empty), Get(0), Op(BrIf, 1, Br, 0, End, End), after)));

        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1), result.Counts);
        Assert.Equal(Body(NoLocals,
            Op(Block, Empty, Loop, Empty), Get(0), Op(If, Empty, Br, 2, End), Op(Br, 0, End, End), after),
            Single(result));
    }

    // Each exit looks at where its own target lands, here the inner of two blocks around the loop or the outer one.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EachExitLooksAtItsOwnTarget(bool innerTraps)
    {
        byte[] after = innerTraps ? Op(End, End, Unreachable, End) : Op(End, End, Return, End, Unreachable);
        var result = LayOut(new(0, NoLocals, Code(
            Op(Block, Empty, Block, Empty, Loop, Empty), Get(0), Op(BrIf, 2), Get(0), Op(BrIf, 1, Br, 0), after)));

        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1, TrapExits: 1), result.Counts);
        Assert.Equal(Body(NoLocals,
            Op(Block, Empty, Block, Empty, Loop, Empty),
            Get(0), innerTraps ? Op(If, Empty, Br, 3, End) : Op(BrIf, 2),
            Get(0), innerTraps ? Op(BrIf, 1) : Op(If, Empty, Br, 2, End),
            Op(Br, 0), after), Single(result));
    }

    // A branch to an outer loop lands at its head, so only the head decides, whatever follows the outer loop.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnExitToAnOuterLoopLooksAtItsHead(bool headTraps)
    {
        var module = Module(Types, [new(0, NoLocals, headTraps
            ? Code(Op(Loop, Empty, Unreachable, Loop, Empty), Get(0), Op(BrIf, 1, Br, 0, End, End))
            : Code(Op(Loop, Empty, Loop, Empty), Get(0), Op(BrIf, 1, Br, 0, End, End, Unreachable)))]);

        var result = new WasmLoopBranchLayout().LayOut(module);

        if (headTraps)
        {
            Assert.Equal(new WasmLoopBranchLayoutCounts(TrapExits: 1), result.Counts);
            Assert.Same(module, result.Module);
        }
        else
        {
            Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1), result.Counts);
            Assert.Equal(Body(NoLocals,
                Op(Loop, Empty, Loop, Empty), Get(0), Op(If, Empty, Br, 2, End), Op(Br, 0, End, End, Unreachable)),
                Single(result));
        }
    }

    // Branches that stay in the loop or are in no loop are not exits: a module without exits or copies is returned as
    // it is.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void BranchesThatLeaveNoLoopStay(int shape)
    {
        byte[] code = shape switch
        {
            0 => Code(Op(Block, Empty), Get(0), Op(BrIf, 0, End)),
            1 => Code(Op(Loop, Empty, Block, Empty), Get(0), Op(BrIf, 0, End), Get(0), Op(BrIf, 0, End)),
            _ => Code(Op(Loop, Empty, Block, Empty), Get(0), Op(BrIf, 1, End, End)),
        };
        var module = Module(Types, [new(0, NoLocals, code)]);

        var result = new WasmLoopBranchLayout().LayOut(module);

        Assert.Equal(default, result.Counts);
        Assert.Same(module, result.Module);
    }

    // if A else B end T br_if 0 becomes if A T br_if 1 else B T br_if 1 end.
    [Fact]
    public void ALoopEndingInATwoArmedIfTakesItsTestIntoBothArms()
    {
        var result = LayOut(new(0, OneI32Local, Code(
            Op(Loop, Empty), Get(0), Op(If, Empty), ThenArm, Op(Else), ElseArm, Op(End), Test, Op(BrIf, 0, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(CopiedTests: 1), result.Counts);
        Assert.Equal(Body(OneI32Local,
            Op(Loop, Empty), Get(0), Op(If, Empty), ThenArm, Test, Op(BrIf, 1, Else), ElseArm, Test, Op(BrIf, 1),
            Op(End, End)), Single(result));
    }

    // An arm that ends in a return or a trap never reaches the test, so it takes no copy.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnArmThatCannotReachItsEndTakesNoTest(bool thenReturns)
    {
        var thenArm = thenReturns ? Op(Return) : ThenArm;
        var elseArm = thenReturns ? ElseArm : Op(Unreachable);
        var result = LayOut(new(0, OneI32Local, Code(
            Op(Loop, Empty), Get(0), Op(If, Empty), thenArm, Op(Else), elseArm, Op(End), Test, Op(BrIf, 0, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(CopiedTests: 1), result.Counts);
        var latch = Code(Test, Op(BrIf, 1));
        Assert.Equal(Body(OneI32Local,
            Op(Loop, Empty), Get(0), Op(If, Empty), thenArm, thenReturns ? [] : latch, Op(Else), elseArm,
            thenReturns ? latch : [], Op(End, End)), Single(result));
    }

    // A test of MaxCopiedTestBytes is copied; one byte longer, the loop keeps its test.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ATestLongerThanTheBoundStays(int over)
    {
        var padding = WasmLoopBodyPlanner.MaxCopiedTestBytes - Test.Length + over;
        var test = Code(Test, Enumerable.Repeat(I32Eqz, padding).ToArray());
        Assert.Equal(WasmLoopBodyPlanner.MaxCopiedTestBytes + over, test.Length);
        var module = Module(Types, [new(0, OneI32Local, Code(
            Op(Loop, Empty), Get(0), Op(If, Empty), ThenArm, Op(Else), ElseArm, Op(End), test, Op(BrIf, 0, End)))]);

        var result = new WasmLoopBranchLayout().LayOut(module);

        if (over == 0)
        {
            Assert.Equal(new WasmLoopBranchLayoutCounts(CopiedTests: 1), result.Counts);
            Assert.Equal(Body(OneI32Local,
                Op(Loop, Empty), Get(0), Op(If, Empty), ThenArm, test, Op(BrIf, 1, Else), ElseArm, test, Op(BrIf, 1),
                Op(End, End)), Single(result));
            return;
        }
        Assert.Equal(new WasmLoopBranchLayoutCounts(TestsOverLimit: 1), result.Counts);
        Assert.Same(module, result.Module);
    }

    // The test must be straight-line code that uses only what it pushes and leaves only the condition, right after a
    // two-armed if without results, with its br_if 0 the loop's last instruction.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    public void OtherLoopEndingsKeepTheirTest(int shape)
    {
        byte[] code = shape switch
        {
            // The test compares a value pushed before the if.
            0 => Code(Op(Loop, Empty), Get(1), Get(0), Op(If, Empty), ThenArm, Op(Else), ElseArm, Op(End), Get(0),
                Op(I32LtS, BrIf, 0, End)),
            // The if has a result.
            1 => Code(Op(Loop, Empty), Get(0), Op(If, I32), Const(1), Op(Else), Const(2), Op(End), Get(0),
                Op(I32LtS, BrIf, 0, End)),
            // Something other than straight-line code follows the if.
            2 => Code(Op(Loop, Empty), Get(0), Op(If, Empty), ThenArm, Op(Else), ElseArm, Op(End, Nop), Test,
                Op(BrIf, 0, End)),
            // The br_if is not the loop's last instruction.
            3 => Code(Op(Loop, Empty), Get(0), Op(If, Empty), ThenArm, Op(Else), ElseArm, Op(End), Test,
                Op(BrIf, 0, Nop, End)),
            // The if has no else.
            4 => Code(Op(Loop, Empty), Get(0), Op(If, Empty), ThenArm, Op(End), Test, Op(BrIf, 0, End)),
            // The if has a result, which the test leaves to the loop's.
            5 => Code(Op(Loop, I32), Get(0), Op(If, I32), Const(1), Op(Else), Const(2), Op(End), Test,
                Op(BrIf, 0, End, Drop)),
            // The test compares a value pushed before the if, then pushes its own condition.
            6 => Code(Op(Loop, I32), Get(1), Get(0), Op(If, Empty), ThenArm, Op(Else), ElseArm, Op(End), Get(0),
                Op(I32LtS), Get(0), Op(BrIf, 0, End, Drop)),
            // The test leaves a value under its condition for the loop's result.
            7 => Code(Op(Loop, I32), Get(0), Op(If, Empty), ThenArm, Op(Else), ElseArm, Op(End), Get(1), Get(0),
                Op(BrIf, 0, End, Drop)),
            // The if takes a parameter (type 0), which each arm drops.
            8 => Code(Op(Loop, Empty), Get(1), Get(0), Op(If, 0, Drop, Else, Drop, End), Test, Op(BrIf, 0, End)),
            // The loop ends with the if, and no test follows it.
            _ => Code(Op(Loop, Empty), Get(0), Op(If, Empty), ThenArm, Op(Else), ElseArm, Op(End, End)),
        };
        var module = Module(Types, [new(0, OneI32Local, code)]);

        var result = new WasmLoopBranchLayout().LayOut(module);

        Assert.Equal(default, result.Counts);
        Assert.Same(module, result.Module);
    }

    // A branch to the if lands after its end, where the test is; with the test moved into the arms it would skip it,
    // so an if that any branch names keeps its test after it.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void AnIfThatABranchNamesKeepsItsTest(int shape)
    {
        var (thenArm, elseArm) = shape switch
        {
            0 => (Code(Op(Br, 0)), ElseArm),
            1 => (ThenArm, Code(Get(1), Op(BrIf, 0), ElseArm)),
            // From a block inside the arm.
            2 => (Code(Op(Block, Empty, Br, 1, End), ThenArm), ElseArm),
            // A br_table whose default is the if.
            3 => (Code(Get(1), Op(BrTable, 1, 1, 0)), ElseArm),
            // A try_table's catch names the if from outside the try_table.
            4 => (Code(Op(TryTable, Empty, 1, CatchAll, 0), ThenArm, Op(End)), ElseArm),
            // A catch of tag 1 names its tag before its label.
            5 => (Code(Op(TryTable, Empty, 1, Catch, 1, 0), ThenArm, Op(End)), ElseArm),
            _ => (Code(Op(RefNull, FuncRef, BrOnNull, 0, Drop), ThenArm), ElseArm),
        };
        var module = Module(Types, [new(0, OneI32Local, Code(
            Op(Loop, Empty), Get(0), Op(If, Empty), thenArm, Op(Else), elseArm, Op(End), Test, Op(BrIf, 0, End)))]);

        var result = new WasmLoopBranchLayout().LayOut(module);

        Assert.Equal(default, result.Counts);
        Assert.Same(module, result.Module);
    }

    // A branch from an arm to the loop continues it without the test, before the layout as after, so the test moves.
    [Fact]
    public void ABranchFromAnArmToTheLoopLeavesTheTestFreeToMove()
    {
        var thenArm = Code(Get(1), Op(BrIf, 1), ThenArm);
        var result = LayOut(new(0, OneI32Local, Code(
            Op(Loop, Empty), Get(0), Op(If, Empty), thenArm, Op(Else), ElseArm, Op(End), Test, Op(BrIf, 0, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(CopiedTests: 1), result.Counts);
        Assert.Equal(Body(OneI32Local,
            Op(Loop, Empty), Get(0), Op(If, Empty), thenArm, Test, Op(BrIf, 1, Else), ElseArm, Test, Op(BrIf, 1),
            Op(End, End)), Single(result));
    }

    // An exit inside an arm is laid out too, and the copied test follows it.
    [Fact]
    public void AnExitInsideAnArmAndTheCopiedTestTogether()
    {
        var result = LayOut(new(0, OneI32Local, Code(
            Op(Loop, Empty), Get(0), Op(If, Empty), Get(1), Op(BrIf, 2, Else), ElseArm, Op(End), Test,
            Op(BrIf, 0, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1, CopiedTests: 1), result.Counts);
        Assert.Equal(Body(OneI32Local,
            Op(Loop, Empty), Get(0), Op(If, Empty), Get(1), Op(If, Empty, Br, 3, End), Test, Op(BrIf, 1, Else),
            ElseArm, Test, Op(BrIf, 1), Op(End, End)), Single(result));
    }

    // Nested loops each take their own layout: the inner loop's copies land inside the outer loop's arm.
    [Fact]
    public void NestedLoopsEachTakeTheirTestIntoTheirArms()
    {
        byte[] Inner(byte[] arms) => Code(Op(Loop, Empty), Get(0), arms, Op(BrIf, 0, End));
        var innerArms = Code(Op(If, Empty), ThenArm, Op(Else), ElseArm, Op(End), Test);
        var result = LayOut(new(0, OneI32Local, Code(
            Op(Loop, Empty), Get(0), Op(If, Empty), Inner(innerArms), Op(Else), ElseArm, Op(End), Test,
            Op(BrIf, 0, End))));

        Assert.Equal(new WasmLoopBranchLayoutCounts(CopiedTests: 2), result.Counts);
        var innerLaidOut = Code(Op(Loop, Empty), Get(0), Op(If, Empty), ThenArm, Test, Op(BrIf, 1, Else), ElseArm, Test,
            Op(BrIf, 1, End, End));
        Assert.Equal(Body(OneI32Local,
            Op(Loop, Empty), Get(0), Op(If, Empty), innerLaidOut, Test, Op(BrIf, 1, Else), ElseArm, Test, Op(BrIf, 1),
            Op(End, End)), Single(result));
    }

    // Bodies without exits or copies are copied as they are; the name section and other custom sections stay, since
    // functions keep their indices and the new locals come after every named one.
    [Fact]
    public void OtherBodiesAndCustomSectionsStay()
    {
        // Function 0 is f, and its local 0 is n.
        byte[] names = [0x01, 0x04, 0x01, 0x00, .. Name("f"), 0x02, 0x06, 0x01, 0x00, 0x01, 0x00, .. Name("n")];
        var plain = new LoopLayoutFunction(0, NoLocals, Code(Get(0), Op(Drop)));
        var module = Module(Types,
            [plain, new(0, NoLocals, Code(Op(Loop, Empty), Get(0), Op(BrIf, 1, Br, 0, End)))],
            ("name", names), ("producers", [0x00]));

        var result = new WasmLoopBranchLayout().LayOut(module);

        var bodies = Bodies(result.Module);
        Assert.Equal([.. NoLocals, .. plain.Code, End], bodies[0]);
        Assert.Equal(Body(NoLocals, Op(Loop, Empty), Get(0), Op(If, Empty, Br, 2, End), Op(Br, 0, End)), bodies[1]);
        byte[] customs = [0x00, .. Unsigned((uint)(Name("name").Length + names.Length)), .. Name("name"), .. names,
            0x00, .. Unsigned((uint)Name("producers").Length + 1), .. Name("producers"), 0x00];
        Assert.Equal(customs, result.Module[^customs.Length..]);
    }

    // Debug information, code metadata and source maps refer to code offsets, which the layout moves.
    [Theory]
    [InlineData(".debug_line")]
    [InlineData("metadata.code.branch_hint")]
    [InlineData("sourceMappingURL")]
    public void SectionsThatReferToCodeOffsetsStopTheLayout(string section)
    {
        var module = Module(Types, [new(0, NoLocals, Code(Op(Loop, Empty), Get(0), Op(BrIf, 1, Br, 0, End)))],
            (section, [0x00]));

        var exception = Assert.Throws<CompilerException>(() => new WasmLoopBranchLayout().LayOut(module));

        Assert.Contains(section, exception.Message, StringComparison.Ordinal);
    }

    // A body the planner cannot read as nested blocks stops the layout loudly, naming what is wrong.
    [Theory]
    [InlineData(0, "a block type names type 9")]
    [InlineData(1, "a heap type over 33 bits")]
    [InlineData(2, "delegate ends the function")]
    [InlineData(3, "after its end")]
    [InlineData(4, "ends inside a block")]
    [InlineData(5, "function 0 names type 9")]
    [InlineData(6, "ends inside a block")]
    [InlineData(7, "a heap type out of range")]
    [InlineData(8, "a heap type out of range")]
    public void MalformedBodiesAreInvalid(int shape, string message)
    {
        var code = shape switch
        {
            // A block type names a type the module does not define.
            0 => Code(Op(Block, 9, End)),
            // A typed reference's heap type is longer than its 33 bits allow.
            1 => Code(Op(Block, 0x63, 0x80, 0x80, 0x80, 0x80, 0x80, 0x00, End)),
            // A typed reference's heap type is past any type index, or below any abstract heap type.
            7 => Code(Op(Block, 0x63, 0x80, 0x80, 0x80, 0x80, 0x10, End)),
            8 => Code(Op(Block, 0x63, 0x80, 0x80, 0x80, 0x80, 0x70, End)),
            // A delegate ends the function's own block.
            2 => Code(Op(DelegateOp, 0)),
            // An instruction follows the function's end.
            3 => Code(Op(End, Nop)),
            // The function ends inside a block.
            4 => Code(Op(Block, Empty)),
            // The function's own type is not defined.
            5 => Code(Op(Loop, Empty), Get(0), Op(BrIf, 1, Br, 0, End)),
            // A loop exits to a block that never ends.
            _ => Code(Op(Block, Empty, Block, Empty, Loop, Empty), Get(0), Op(BrIf, 2, Br, 0, End)),
        };
        var module = shape == 5
            ? Module(Types, [new(9, NoLocals, code)])
            : Module(Types, [new(0, NoLocals, code)]);

        var exception = Assert.Throws<CompilerException>(() => new WasmLoopBranchLayout().LayOut(module));

        Assert.Contains(message, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABranchPastTheFunctionIsInvalid()
    {
        var module = Module(Types, [new(0, NoLocals, Code(Op(Loop, Empty), Get(0), Op(BrIf, 2, Br, 0, End)))]);

        Assert.Throws<CompilerException>(() => new WasmLoopBranchLayout().LayOut(module));
        Assert.Throws<ArgumentNullException>(() => new WasmLoopBranchLayout().LayOut(null!));
    }

    [Fact]
    public void TheEditorLaysOutTheFileItReadsAndWritesTheResult()
    {
        var module = Module(Types, [new(0, NoLocals, Code(Op(Loop, Empty), Get(0), Op(BrIf, 1, Br, 0, End)))]);
        var files = new MemoryFiles { ["in.wasm"] = module };
        var editor = new WasmCoreModuleLoopBranchLayoutEditor(files, files, new WasmLoopBranchLayout());

        var counts = editor.LayOut("in.wasm", "out.wasm");

        Assert.Equal(new WasmLoopBranchLayoutCounts(Exits: 1), counts);
        Assert.Equal(new WasmLoopBranchLayout().LayOut(module).Module, files["out.wasm"]);
        Assert.Throws<ArgumentException>(() => editor.LayOut(" ", "out.wasm"));
        Assert.Throws<ArgumentException>(() => editor.LayOut("in.wasm", " "));
        var layout = new WasmLoopBranchLayout();
        Assert.Throws<ArgumentNullException>(() => new WasmCoreModuleLoopBranchLayoutEditor(null!, files, layout));
        Assert.Throws<ArgumentNullException>(() => new WasmCoreModuleLoopBranchLayoutEditor(files, null!, layout));
        Assert.Throws<ArgumentNullException>(() => new WasmCoreModuleLoopBranchLayoutEditor(files, files, null!));
    }

    private static WasmLoopBranchLayoutResult LayOut(LoopLayoutFunction function) =>
        new WasmLoopBranchLayout().LayOut(Module(Types, [function]));

    private static byte[] Single(WasmLoopBranchLayoutResult result) => Assert.Single(Bodies(result.Module));

    private static byte[] Body(byte[] locals, params byte[][] code) => [.. locals, .. Code(code), End];

    private sealed class MemoryFiles : Dictionary<string, byte[]>, IByteFileReader, IByteFileWriter
    {
        public byte[] Read(string path) => this[path];

        public void Write(string path, byte[] content) => this[path] = content;
    }
}
