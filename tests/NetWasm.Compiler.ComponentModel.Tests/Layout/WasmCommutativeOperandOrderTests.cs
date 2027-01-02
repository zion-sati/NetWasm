// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Text.Json;
using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;
using Editor = NetWasm.Compiler.ComponentModel.Layout.WasmCoreModuleCommutativeOperandOrderEditor;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmCommutativeOperandOrderTests
{
    private const byte I32Mul = 0x6C;
    private const byte I32And = 0x71;
    private const byte I32Or = 0x72;
    private const byte I32Xor = 0x73;
    private const byte I64Add = 0x7C;
    private const byte I64Mul = 0x7E;
    private const byte I64And = 0x83;
    private const byte I64Or = 0x84;
    private const byte I64Xor = 0x85;
    private const byte I32Shl = 0x74;
    private const byte F32Add = 0x92;
    private const byte F64Mul = 0xA2;
    private const byte Select = 0x1B;
    private const byte Try = 0x06;

    // (i32) -> (i32)
    private static readonly (byte[], byte[])[] Types = [([I32], [I32])];
    // Locals 1 to 6, each an i32.
    private static readonly byte[] SixLocals = [0x01, 0x06, I32];

    // The store address of a[k] = a[k] + v: wasm-opt's tee-first order becomes the load address's get-first one. No
    // loop carries l5, so the multiply that tees k over the l5 it reads keeps its order.
    [Fact]
    public void ATeeAndAGetOfALowerLocalSwap()
    {
        var result = Order(Code(Get(2), Get(5), Op(I32Mul), Tee(5), Get(4), Op(I32Add)));

        Assert.Equal(1, result.Swapped);
        Assert.Equal(Body(Get(4), Get(2), Get(5), Op(I32Mul), Tee(5), Op(I32Add)), Single(result));
    }

    // A build that merges similar functions passes typed references, in locals and block types, which the order reads
    // past: the operations around them still take their order.
    [Fact]
    public void TypedReferencesInLocalsAndBlockTypesAreReadPast()
    {
        byte[] reference = [0x64, 0xC0, 0x00];
        byte[] locals = [0x02, 0x06, I32, 0x01, .. reference];
        var result = new WasmCommutativeOperandOrder().Order(Module(Types, [new(0, locals, Code(
            Op(Block), reference, Get(7), Op(End, Drop), Get(5), Get(4), Op(I32Or)))]));

        Assert.Equal(1, result.Swapped);
        Assert.Equal([.. locals, .. Code(Op(Block), reference, Get(7), Op(End, Drop), Get(4), Get(5), Op(I32Or)), End],
            Single(result));
    }

    // A get of a higher local moves after a tee of a lower one, and two gets take their locals' order.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void TheLowerLocalComesFirst(int shape)
    {
        var (code, ordered) = shape == 0
            ? (Code(Get(4), Get(1), Tee(3), Op(I32And)), Code(Get(1), Tee(3), Get(4), Op(I32And)))
            : (Code(Get(5), Get(4), Op(I32Or)), Code(Get(4), Get(5), Op(I32Or)));

        var result = Order(code);

        Assert.Equal(1, result.Swapped);
        Assert.Equal(Body(ordered), Single(result));
    }

    // An accumulator's get that comes first stays there, though the other operand gets a lower local: the result is set
    // or teed straight back to its local, and nothing in the innermost loop writes the local before the get.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void AnAccumulatorStaysFirst(int shape)
    {
        var ored = Code(Get(5), Get(4), Op(I32Or), Set(5));
        var closed = Code(Op(Block, Empty), Op(End), Get(0), Op(If, Empty), Op(End), Op(TryTable, Empty, 0x00), Op(End),
            Op(Try, Empty), Op(DelegateOp, 0x00));
        var code = shape switch
        {
            0 => InLoop(ored),
            // The result is teed.
            1 => InLoop(Code(Get(5), Get(4), Op(I32Or), Tee(5)), I32),
            // In a block, an if and a try_table inside the loop.
            2 => InLoop(Code(Op(Block, Empty), Get(0), Op(If, Empty), Op(TryTable, Empty, 0x00), ored, Op(End),
                Op(End), Op(End))),
            // A write before the loop is the value the loop carries in.
            3 => Code(Get(0), Set(5), InLoop(ored)),
            // In a loop inside a loop that wrote the local before it.
            4 => InLoop(Code(Get(0), Set(5), InLoop(ored))),
            // After an inner loop that closes a block, an if, a try_table and a try that a delegate ends.
            _ => InLoop(Code(InLoop(closed), ored)),
        };
        var module = Module(Types, [new(0, SixLocals, code)]);

        var result = new WasmCommutativeOperandOrder().Order(module);

        Assert.Equal(0, result.Swapped);
        Assert.Same(module, result.Module);
    }

    // Nothing moves an accumulator's get first: where the other operand comes first, both stay.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AnAccumulatorIsNotMovedFirst(int shape)
    {
        var code = shape switch
        {
            // l5 ^= (l4 = l1 + 1), with a tee of a lower local first.
            0 => InLoop(Code(Get(1), Const(1), Op(I32Add), Tee(4), Get(5), Op(I32Xor), Set(5))),
            // The result is teed, and the other operand is a get of a lower local.
            1 => InLoop(Code(Get(3), Get(5), Op(I32Add), Tee(5)), I32),
            // The other operand names no local.
            _ => InLoop(Code(Get(1), Const(2), Op(I32Shl), Get(5), Op(I32Add), Set(5))),
        };
        var module = Module(Types, [new(0, SixLocals, code)]);

        var result = new WasmCommutativeOperandOrder().Order(module);

        Assert.Equal(0, result.Swapped);
        Assert.Same(module, result.Module);
    }

    // Only a get is an accumulator: the tee of l4 goes by its local and moves after the get of l3.
    [Fact]
    public void ATeeOfTheResultsLocalIsNoAccumulator()
    {
        var result = Order(InLoop(Code(Get(1), Tee(4), Get(3), Op(I32Add), Set(4))));

        Assert.Equal(1, result.Swapped);
        Assert.Equal(Body(InLoop(Code(Get(3), Get(1), Tee(4), Op(I32Add), Set(4)))), Single(result));
    }

    // A get of the result's local that reads no value a loop carries goes by its local: l3 moves ahead of l5.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void OnlyALoopCarriesAnAccumulator(int shape)
    {
        Func<byte[], byte[]> around = shape switch
        {
            // No loop.
            0 => added => added,
            // A block and no loop.
            1 => added => Code(Op(Block, I32), added, Op(End)),
            // After the loop.
            2 => added => Code(InLoop([]), added),
            // The loop wrote the local earlier in the iteration, as wasm-opt does when it gives an unrelated value
            // the same local.
            3 => added => InLoop(Code(Get(1), Set(5), added), I32),
            // It wrote it in a block that has ended.
            4 => added => InLoop(Code(Op(Block, Empty), Get(1), Set(5), Op(End), added), I32),
            // Before an inner loop that has ended, with a try in it that a delegate ends.
            5 => added => InLoop(Code(Get(1), Set(5), InLoop(Code(Op(Try, Empty), Op(DelegateOp, 0x00))), added), I32),
            // It teed it earlier in the iteration.
            _ => added => InLoop(Code(Get(1), Tee(5), Op(Drop), added), I32),
        };

        var result = Order(around(Code(Get(5), Get(3), Op(I32Add), Tee(5))));

        Assert.Equal(1, result.Swapped);
        Assert.Equal(Body(around(Code(Get(3), Get(5), Op(I32Add), Tee(5)))), Single(result));
    }

    // Each i32 and i64 add, mul, and, or and xor orders its operands; no other operation does.
    [Theory]
    [InlineData(I32Add, true)]
    [InlineData(I32Mul, true)]
    [InlineData(I32And, true)]
    [InlineData(I32Or, true)]
    [InlineData(I32Xor, true)]
    [InlineData(I64Add, true)]
    [InlineData(I64Mul, true)]
    [InlineData(I64And, true)]
    [InlineData(I64Or, true)]
    [InlineData(I64Xor, true)]
    [InlineData(I32Sub, false)]
    [InlineData(I32Shl, false)]
    [InlineData(F32Add, false)]
    [InlineData(F64Mul, false)]
    public void OnlyCommutativeIntegerOperationsSwap(byte operation, bool swaps)
    {
        var result = Order(Code(Get(5), Get(4), Op(operation)));

        Assert.Equal(swaps ? 1 : 0, result.Swapped);
        Assert.Equal(Body(swaps ? Code(Get(4), Get(5), Op(operation)) : Code(Get(5), Get(4), Op(operation))),
            Single(result));
    }

    // Moving a get of a local past code that writes it would read the other value of the local.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void AGetStaysWhereTheOtherOperandWritesItsLocal(int shape)
    {
        var code = shape switch
        {
            // The tee's subtree tees the get's local first.
            0 => Code(Get(1), Tee(4), Get(6), Op(I32Add), Tee(5), Get(4), Op(I32Add)),
            // It sets it.
            1 => Code(Get(1), Get(2), Set(4), Tee(5), Get(4), Op(I32Add)),
            // The get comes first, and the tee's subtree writes it before teeing a lower local.
            2 => Code(Get(4), Get(1), Tee(4), Tee(3), Op(I32Add)),
            // In a loop, a get of the result's local after an operand that sets it.
            3 => InLoop(Code(Get(1), Get(2), Set(5), Tee(4), Get(5), Op(I32Add), Set(5))),
            // After one that tees it.
            _ => InLoop(Code(Get(1), Tee(5), Get(5), Op(I32Add), Set(5))),
        };
        var module = Module(Types, [new(0, SixLocals, code)]);

        var result = new WasmCommutativeOperandOrder().Order(module);

        Assert.Equal(0, result.Swapped);
        Assert.Same(module, result.Module);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void OperandsThatAreNotTwoLocalRunsStay(int shape)
    {
        var code = shape switch
        {
            // Neither is a single get.
            0 => Code(Get(1), Tee(5), Get(2), Tee(4), Op(I32Add)),
            // One names no local.
            1 => Code(Const(3), Get(1), Op(I32Add)),
            // Both name the same local.
            2 => Code(Get(1), Tee(4), Get(4), Op(I32Add)),
            // Code that leaves nothing runs between the operands.
            3 => Code(Get(5), Const(0), Set(6), Get(4), Op(I32Add)),
            // An instruction the order does not follow runs between them.
            4 => Code(Get(5), Op(Nop), Get(4), Op(I32Add)),
            // A block computes the first.
            5 => Code(Op(Block, I32), Get(5), Op(End), Get(4), Op(I32Add)),
            // The first tees a value a call computes, so its code is not followed from its start.
            _ => Code(Get(0), Op(Call, 0x00), Tee(3), Get(1), Op(I32Add)),
        };
        var module = Module(Types, [new(0, SixLocals, code)]);

        var result = new WasmCommutativeOperandOrder().Order(module);

        Assert.Equal(0, result.Swapped);
        Assert.Same(module, result.Module);
    }

    // a[j] = a[j - 1] after a[j - 1] was stored, as unrolling leaves it: l1 is the data address, l3 the index and l2
    // the shifted index, which the first address tees and the second computes again from the next index.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ARepeatedOperationTakesTheOrderOfTheFirst(int shape)
    {
        var first = Code(Get(3), Const(3), Op(I32Shl), Tee(2), Get(1), Op(I32Add), Op(Drop));
        var ordered = Code(Get(1), Get(3), Const(3), Op(I32Shl), Tee(2), Op(I32Add), Op(Drop));
        var (index, between) = shape switch
        {
            // (l3 + 1) - 1, by itself, from a local that holds l3 + 1, and past a call and a branch out.
            0 => (Code(Get(3), Const(1), Op(I32Add), Const(1), Op(I32Sub)), Code()),
            1 => (Code(Get(4), Const(-1), Op(I32Add)), Code(Get(3), Const(1), Op(I32Add), Set(4))),
            2 => (Get(3), Code(Get(0), Op(Call, 0x00), Op(Drop))),
            _ => (Get(3), Code(Op(Block, Empty), Get(0), Op(BrIf, 0x00))),
        };
        var end = shape == 3 ? Op(End) : [];
        var again = Code(index, Const(3), Op(I32Shl));

        var result = Order(Code(first, between, again, Get(1), Op(I32Add), Op(Drop), end, Get(0)));

        Assert.Equal(2, result.Swapped);
        Assert.Equal(Body(ordered, between, Get(1), again, Op(I32Add), Op(Drop), end, Get(0)), Single(result));
    }

    // The first operation's order holds whichever operand it had first, so a later one can move a lower local second.
    [Fact]
    public void ARepeatedOperationIsNotOrderedByItsLocals()
    {
        var first = Code(Get(3), Const(3), Op(I32Shl), Get(1), Op(I32Add), Op(Drop));

        var result = Order(Code(first, Get(1), Get(3), Const(3), Op(I32Shl), Tee(2), Op(I32Add), Op(Drop), Get(0)));

        Assert.Equal(1, result.Swapped);
        Assert.Equal(Body(first, Get(3), Const(3), Op(I32Shl), Tee(2), Get(1), Op(I32Add), Op(Drop), Get(0)), Single(result));
    }

    // Nothing is known of a local's value once it is set or control can arrive from elsewhere, so the second operation
    // is another one, which its operands' locals do not order.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void AnOperationOnOtherValuesIsNoRepetition(int shape)
    {
        var address = Code(Get(3), Const(3), Op(I32Shl), Get(1), Op(I32Add), Op(Drop));
        var ordered = Code(Get(1), Get(3), Const(3), Op(I32Shl), Tee(2), Op(I32Add), Op(Drop));
        var code = shape switch
        {
            0 => Code(ordered, Get(0), Set(3), address, Get(0)),
            1 => Code(ordered, Op(Loop, Empty), address, Op(End), Get(0)),
            2 => Code(Op(Block, Empty), ordered, Op(End), address, Get(0)),
            3 => Code(Get(0), Op(If, Empty), ordered, Op(Else), address, Op(End), Get(0)),
            // Another operation on the same values.
            4 => Code(ordered, Get(3), Const(3), Op(I32Shl), Get(1), Op(I32Mul), Op(Drop), Get(0)),
            // What a select gives is not followed.
            _ => Code(
                Get(1), Get(3), Get(0), Get(0), Op(Select), Tee(2), Op(I32Add), Op(Drop),
                Get(3), Get(0), Get(0), Op(Select), Get(1), Op(I32Add), Op(Drop), Get(0)),
        };
        var module = Module(Types, [new(0, SixLocals, code)]);

        var result = new WasmCommutativeOperandOrder().Order(module);

        Assert.Equal(0, result.Swapped);
        Assert.Same(module, result.Module);
    }

    // l1 + 5 again, from l1 + 2: a sum of other operands, which stay as they are.
    [Fact]
    public void AnEqualSumOfOtherOperandsSetsNoOrder()
    {
        var module = Module(Types, [new(0, SixLocals, Code(
            Const(5), Get(1), Op(I32Add), Op(Drop), Get(1), Const(2), Op(I32Add), Tee(4), Const(3), Op(I32Add)))]);

        Assert.Equal(0, new WasmCommutativeOperandOrder().Order(module).Swapped);
    }

    // The second operand writes the local the first reads, so the two cannot trade places even to repeat an order.
    [Fact]
    public void ARepeatedOperationWhoseOperandsCannotMoveStays()
    {
        var first = Code(Get(3), Const(3), Op(I32Shl), Get(1), Op(I32Add), Op(Drop));
        var module = Module(Types, [new(0, SixLocals, Code(
            first, Get(1), Get(3), Const(3), Op(I32Shl), Tee(1), Op(I32Add)))]);

        Assert.Equal(0, new WasmCommutativeOperandOrder().Order(module).Swapped);
    }

    // An operation inside an operand orders its own operands first, and the operand then moves as one run.
    [Fact]
    public void NestedOperationsEachOrderTheirOperands()
    {
        var result = Order(Code(Get(3), Get(2), Op(I32Add), Tee(6), Get(5), Op(I32Add)));

        Assert.Equal(2, result.Swapped);
        Assert.Equal(Body(Get(5), Get(2), Get(3), Op(I32Add), Tee(6), Op(I32Add)), Single(result));
    }

    // Every body is ordered, a body with nothing to order keeps its bytes, and the other sections stay.
    [Fact]
    public void EachBodyIsOrderedAndTheRestOfTheModuleStays()
    {
        var plain = new LoopLayoutFunction(0, SixLocals, Code(Get(4), Get(5), Op(I32Add)));
        var module = Module(Types,
            [
                plain,
                new(0, SixLocals, Code(Get(5), Get(4), Op(I32Add))),
                new(0, SixLocals, Code(Get(6), Get(1), Op(I32Xor))),
            ],
            ("producers", [0x00]));

        var result = new WasmCommutativeOperandOrder().Order(module);

        Assert.Equal(2, result.Swapped);
        Assert.Equal(module.Length, result.Module.Length);
        var bodies = Bodies(result.Module);
        Assert.Equal(Body(plain.Code), bodies[0]);
        Assert.Equal(Body(Get(4), Get(5), Op(I32Add)), bodies[1]);
        Assert.Equal(Body(Get(1), Get(6), Op(I32Xor)), bodies[2]);
        Assert.Equal(module[^13..], result.Module[^13..]);
        Assert.Equal(Body(Get(6), Get(1), Op(I32Xor)), Bodies(module)[2]);
    }

    // Debug information, code metadata and source maps refer to code offsets, which a swap moves.
    [Theory]
    [InlineData(".debug_line")]
    [InlineData("metadata.code.branch_hint")]
    [InlineData("sourceMappingURL")]
    public void SectionsThatReferToCodeOffsetsStopTheOrder(string section)
    {
        var module = Module(Types, [new(0, SixLocals, Code(Get(5), Get(4), Op(I32Add)))], (section, [0x00]));

        var exception = Assert.Throws<CompilerException>(() => new WasmCommutativeOperandOrder().Order(module));

        Assert.Contains(section, exception.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => new WasmCommutativeOperandOrder().Order(null!));
    }

    // Each function runs on each input before and after the order and returns the same: one whose operands swap at
    // several depths, one whose tee's subtree writes the local the other operand reads, one with i64 operations, one
    // whose tee's subtree passes two values to a call, which the order does not follow, so the operands stay, and one
    // whose loop accumulates into locals, where a get that comes first stays there only if the loop has not written its
    // local before it. The values show which order each ran in.
    [Fact]
    public void EveryFunctionReturnsWhatItReturnedBeforeTheOrder()
    {
        // Locals 1 to 3 are i32s and 4 to 6 i64s.
        byte[] i64Locals = [0x02, 0x03, I32, 0x03, I64];
        // a[4 + k] = a[4 + k] + 7 over memory, with k = l2 * l5 teed to l5: the store's address in wasm-opt's tee-first
        // order and the load's with gets. Then a[l5 + l4] + ((l3 ^ l2), teed to l6, | l5).
        var swapped = new LoopLayoutFunction(0, SixLocals, Code(
            Get(0), Const(31), Op(I32And), Set(2), Get(2), Const(3), Op(I32Add), Set(5), Const(4), Set(4),
            Get(2), Get(5), Op(I32Mul), Tee(5), Get(4), Op(I32Add), Const(2), Op(I32Shl),
            Get(4), Get(5), Op(I32Add), Const(2), Op(I32Shl), Op(0x28, 0x02, 0x00), Const(7), Op(I32Add),
            Op(0x36, 0x02, 0x00),
            Get(5), Get(4), Op(I32Add), Const(2), Op(I32Shl), Op(0x28, 0x02, 0x00),
            Get(3), Get(2), Op(I32Xor), Tee(6), Get(5), Op(I32Or), Op(I32Add)));
        // (l1 = x + 10, teed to 5) * l1: the get must read l1 after the tee writes it.
        var written = new LoopLayoutFunction(0, SixLocals, Code(
            Get(0), Set(1), Get(1), Const(10), Op(I32Add), Tee(1), Tee(5), Get(1), Op(I32Mul)));
        // With l4 = x and l5 = x + 5: ((l6 = l4 * 3) + l5) * (l5 ^ l4), in i64.
        var wide = new LoopLayoutFunction(0, i64Locals, Code(
            Get(0), Op(0xAD), Tee(4), Op(I64Const, 5), Op(I64Add), Set(5),
            Get(4), Op(I64Const, 3), Op(I64Mul), Tee(6), Get(5), Op(I64Add),
            Get(5), Get(4), Op(I64Xor), Op(I64Mul), Op(0xA7)));
        // With l4 = 5x and l2 = x + 1: x + (l3 = f4(l4, l2)), where f4 multiplies its two arguments.
        var called = new LoopLayoutFunction(0, SixLocals, Code(
            Get(0), Const(5), Op(I32Mul), Set(4), Get(0), Const(1), Op(I32Add), Set(2),
            Get(0), Get(4), Get(2), Op(Call, 4), Tee(3), Op(I32Add)));
        var multiply = new LoopLayoutFunction(1, [0x00], Code(Get(0), Get(1), Op(I32Mul)));
        // With l5 = x, l4 = x + 6 and l2 = x + 1, three times: l5 = (x + 3) + l5 in a block, l6 = l6 ^ (l4 = l4 + 1),
        // l5 = l5 * l2, which reads the l5 just written, and l3 = (l3 = x + 1) * l3, whose get must read the tee; then
        // (l6 + l5) ^ l3.
        var accumulated = new LoopLayoutFunction(0, SixLocals, Code(
            Get(0), Set(5), Get(0), Const(6), Op(I32Add), Set(4), Get(0), Const(1), Op(I32Add), Set(2),
            Op(Loop, Empty),
            Op(Block, Empty), Get(0), Const(3), Op(I32Add), Get(5), Op(I32Add), Set(5), Op(End),
            Get(6), Get(4), Const(1), Op(I32Add), Tee(4), Op(I32Xor), Set(6),
            Get(5), Get(2), Op(I32Mul), Set(5),
            Get(0), Const(1), Op(I32Add), Tee(3), Get(3), Op(I32Mul), Set(3),
            Get(1), Const(1), Op(I32Add), Tee(1), Const(3), Op(I32LtS), Op(BrIf, 0x00),
            Op(End),
            Get(6), Get(5), Op(I32Add), Get(3), Op(I32Xor)));
        // With i = x & 31: memory at 8 + 4i takes x + 9 and is read back from 4 * ((i + 1) - 1) + 8, the operands in the
        // other order.
        var repeated = new LoopLayoutFunction(0, SixLocals, Code(
            Get(0), Const(31), Op(I32And), Set(3), Const(8), Set(1),
            Get(1), Get(3), Const(2), Op(I32Shl), Tee(2), Op(I32Add), Get(0), Const(9), Op(I32Add),
            Op(0x36, 0x02, 0x00),
            Get(3), Const(1), Op(I32Add), Const(1), Op(I32Sub), Const(2), Op(I32Shl), Get(1), Op(I32Add),
            Op(0x28, 0x02, 0x00)));
        var module = ExportingModule(
            [([I32], [I32]), ([I32, I32], [I32])], [swapped, written, wide, called, multiply, accumulated, repeated]);

        var result = new WasmCommutativeOperandOrder().Order(module);

        // What each returns first, so an order that changes a function fails by its results.
        var before = Run(module);
        var after = Run(result.Module);
        Assert.Equal(before, after);
        // f0(2): k = 2 * 5, a[14] becomes 7, and (0 ^ 2) | 10 is 10.
        Assert.Equal("17", after[("f0", 2)]);
        // f1(2): (2 + 10) * 12.
        Assert.Equal("144", after[("f1", 2)]);
        // f2(2): (6 + 7) * (7 ^ 2).
        Assert.Equal("65", after[("f2", 2)]);
        // f3(2): 2 + 10 * 3.
        Assert.Equal("32", after[("f3", 2)]);
        // f5(2): l5 is 7, 21, 26, 78, 83 and 249, l6 9, 3 and 8, and l3 9: (8 + 249) ^ 9.
        Assert.Equal("264", after[("f5", 2)]);
        // f6(2): 2 + 9.
        Assert.Equal("11", after[("f6", 2)]);
        Assert.Equal(9, result.Swapped);
        Assert.Equal(Bodies(module)[1], Bodies(result.Module)[1]);
        Assert.Equal(Bodies(module)[3], Bodies(result.Module)[3]);
    }

    [Fact]
    public void TheEditorOrdersTheFileItReadsAndWritesTheResult()
    {
        var module = Module(Types, [new(0, SixLocals, Code(Get(5), Get(4), Op(I32Add)))]);
        var files = new MemoryFiles { ["in.wasm"] = module };
        var order = new WasmCommutativeOperandOrder();
        var editor = new Editor(files, files, order);

        Assert.Equal(1, editor.Order("in.wasm", "out.wasm"));
        Assert.Equal(order.Order(module).Module, files["out.wasm"]);
        Assert.Throws<ArgumentException>(() => editor.Order(" ", "out.wasm"));
        Assert.Throws<ArgumentException>(() => editor.Order("in.wasm", " "));
        Assert.Throws<ArgumentNullException>(() => new Editor(null!, files, order));
        Assert.Throws<ArgumentNullException>(() => new Editor(files, null!, order));
        Assert.Throws<ArgumentNullException>(() => new Editor(files, files, null!));
    }

    private static WasmCommutativeOperandOrderResult Order(byte[] code) =>
        new WasmCommutativeOperandOrder().Order(Module(Types, [new(0, SixLocals, code)]));

    private static byte[] Single(WasmCommutativeOperandOrderResult result) => Assert.Single(Bodies(result.Module));

    private static byte[] Body(params byte[][] code) => [.. SixLocals, .. Code(code), End];

    // The code as the body of a loop of the block type.
    private static byte[] InLoop(byte[] code, byte type = Empty) => Code(Op(Loop, type), code, Op(End));

    // Types, functions, one page of memory, each function exported as f<index>, and the code.
    private static byte[] ExportingModule((byte[] Parameters, byte[] Results)[] types, LoopLayoutFunction[] functions)
    {
        var bodies = Bodies(Module(types, functions));
        List<byte> bytes = [0x00, 0x61, 0x73, 0x6d, 0x01, 0x00, 0x00, 0x00];
        List<byte> typeSection = [.. Unsigned((uint)types.Length)];
        foreach (var (parameters, results) in types)
        {
            typeSection.AddRange([0x60, .. Unsigned((uint)parameters.Length), .. parameters]);
            typeSection.AddRange([.. Unsigned((uint)results.Length), .. results]);
        }
        Section(bytes, 1, [.. typeSection]);
        Section(bytes, 3,
            [.. Unsigned((uint)functions.Length), .. functions.SelectMany(static function => Unsigned(function.Type))]);
        Section(bytes, 5, [0x01, 0x00, 0x01]);
        List<byte> exports = [.. Unsigned((uint)functions.Length)];
        for (var index = 0; index < functions.Length; index++)
        {
            exports.AddRange([.. Name("f" + index), 0x00, .. Unsigned((uint)index)]);
        }
        Section(bytes, 7, [.. exports]);
        List<byte> code = [.. Unsigned((uint)bodies.Count)];
        foreach (var body in bodies) code.AddRange([.. Unsigned((uint)body.Length), .. body]);
        Section(bytes, 10, [.. code]);
        return [.. bytes];
    }

    private static void Section(List<byte> module, byte id, byte[] contents)
    {
        module.Add(id);
        module.AddRange(Unsigned((uint)contents.Length));
        module.AddRange(contents);
    }

    // What each export returns on each input, from a fresh instance per call.
    private static Dictionary<(string, int), string> Run(byte[] module)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, module);
            var start = new ProcessStartInfo("node") { RedirectStandardError = true, RedirectStandardOutput = true };
            start.ArgumentList.Add("-e");
            start.ArgumentList.Add("""
                const fs = require('node:fs');
                const compiled = new WebAssembly.Module(fs.readFileSync(process.argv[1]));
                const out = [];
                const names = Object.keys(new WebAssembly.Instance(compiled).exports);
                for (const name of names) for (const input of [0, 1, 2, 7, -3, 1000]) {
                  out.push([name, input, `${new WebAssembly.Instance(compiled).exports[name](input)}`]);
                }
                console.log(JSON.stringify(out));
                """);
            start.ArgumentList.Add(path);
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEnd();
            var error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, error);
            return JsonSerializer.Deserialize<JsonElement[][]>(output)!
                .ToDictionary(row => (row[0].GetString()!, row[1].GetInt32()), row => row[2].GetString()!);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private sealed class MemoryFiles : Dictionary<string, byte[]>, IByteFileReader, IByteFileWriter
    {
        public byte[] Read(string path) => this[path];

        public void Write(string path, byte[] content) => this[path] = content;
    }
}
