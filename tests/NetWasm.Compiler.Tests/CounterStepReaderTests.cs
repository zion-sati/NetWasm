// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class CounterStepReaderTests
{
    // The store is the code's last instruction and the operation the producer of its value, with its two operands the
    // two before it; the stub reads the given constant at either operand. A counter is a loaded local or argument.
    // A step may come before another store, as a self tail call stores its arguments right to left.
    [Theory]
    [InlineData("local + constant", CilOperation.Add, 1, "local 2")]
    [InlineData("local + constant", CilOperation.Add, -1, "local 2")]
    [InlineData("constant + local", CilOperation.Add, 1, "local 2")]
    [InlineData("local + constant", CilOperation.Subtract, 1, "local 2")]
    [InlineData("local + constant", CilOperation.Subtract, -1, "local 2")]
    [InlineData("local + constant", CilOperation.Add, 2, null)]
    [InlineData("local + constant", CilOperation.Add, 0, null)]
    [InlineData("constant + local", CilOperation.Subtract, 1, null)]
    [InlineData("constant + local", CilOperation.Add, 2, null)]
    [InlineData("local + constant", CilOperation.Multiply, 1, null)]
    [InlineData("local + local", CilOperation.Add, 1, null)]
    [InlineData("argument + constant", CilOperation.Add, 1, "argument 2")]
    [InlineData("argument + constant", CilOperation.Subtract, 1, "argument 2")]
    [InlineData("constant + argument", CilOperation.Add, -1, "argument 2")]
    [InlineData("address + constant", CilOperation.Add, 1, null)]
    [InlineData("constant + constant", CilOperation.Add, 1, null)]
    [InlineData("argument + constant before another store", CilOperation.Subtract, 1, "argument 2")]
    [InlineData("argument + constant before another store", CilOperation.Add, 2, null)]
    public void ReadsTheSlotSteppedByOne(string operands, CilOperation operation, long constant, string? counter)
    {
        var producers = Producers(Code(operands, operation));
        var code = producers.Body.Instructions;
        var pairs = new Pairs(new OperandPair(0, 1));
        var reader = new CounterStepReader(pairs, new Constants(code, constant), new SlotAccessReader());

        var step = reader.Read(producers, 0, code.Length - 1);
        Assert.Equal(counter, step is { Slot: var slot }
            ? (slot.IsArgument ? "argument " : "local ") + slot.Index
            : null);
        // The step adds the constant, or subtracts it.
        Assert.Equal(counter is null ? null : (int?)(operation == CilOperation.Add ? constant : -constant), step?.Step);
        // Operands are asked for only of an addition or subtraction, ending just before it.
        Assert.Equal(operation is CilOperation.Add or CilOperation.Subtract ? new[] { (0, 1) } : [], pairs.Asked);
    }

    // The producer of the stored value is the step, not the instruction just before the store: the other argument's
    // product is no step, so a reader that took it would find none.
    [Fact]
    public void TheStepIsTheStoredValuesProducer()
    {
        var producers = Producers(Code("argument + constant before another store", CilOperation.Subtract));

        Assert.Equal(CilOperation.Multiply, producers.Body.Instructions[^3].Operation);
        Assert.Equal(2, producers.FindTop(producers.Body.Instructions.Length - 1));
    }

    // A value the block received, which no instruction in it pushed, is no step, and no operands are asked for.
    [Fact]
    public void AValueFromBeforeTheBlockIsNoStep()
    {
        var body = LoopFixture.Body(new CilBuilder().Local(CilOperation.StoreLocal, 2));
        var producers = new StackSlotProducers(body, new Dictionary<int, ImmutableArray<CliValueKind>>
        {
            [body.Instructions[0].Offset] = [CliValueKind.I4],
        });
        var pairs = new Pairs(new OperandPair(0, 1));

        Assert.Null(new CounterStepReader(pairs, new Constants(body.Instructions, 1), new SlotAccessReader()).Read(producers, 0, 0));
        Assert.Empty(pairs.Asked);
    }

    // The slot reader decides what a counter's load is: one that reads no instruction as a load finds no counter.
    [Fact]
    public void TheSlotReaderSaysWhatALoadIs()
    {
        var producers = Producers(Code("local + constant", CilOperation.Add));
        var code = producers.Body.Instructions;

        Assert.Null(new CounterStepReader(new Pairs(new OperandPair(0, 1)), new Constants(code, 1), new Stores())
            .Read(producers, 0, code.Length - 1));
    }

    // The operands are asked for in the store's block, ending just before the operation; with none, there is no step.
    [Fact]
    public void NoStepWithoutBothOperands()
    {
        var producers = Producers(Code("local + constant", CilOperation.Add));
        var code = producers.Body.Instructions;
        var pairs = new Pairs(null);

        Assert.Null(new CounterStepReader(pairs, new Constants(code, 1), new SlotAccessReader()).Read(producers, 5, code.Length - 1));
        Assert.Equal(new[] { (5, code.Length - 3) }, pairs.Asked);
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new CounterStepReader(new Pairs(null), new Constants([], 1), new SlotAccessReader()).Read(null!, 0, 0));
        Assert.Throws<ArgumentNullException>(() => new CounterStepReader(null!, new Constants([], 1), new SlotAccessReader()));
        Assert.Throws<ArgumentNullException>(() => new CounterStepReader(new Pairs(null), null!, new SlotAccessReader()));
        Assert.Throws<ArgumentNullException>(() => new CounterStepReader(new Pairs(null), new Constants([], 1), null!));
    }

    // operand, operand, operation, stloc 2; or ldarg 2, ldc 1, operation, the other argument's product, starg 1,
    // starg 2.
    private static CilBuilder Code(string operands, CilOperation operation) => operands switch
    {
        "argument + constant before another store" => new CilBuilder().Local(CilOperation.LoadArgument, 2)
            .Op(CilOperation.LoadInt32, 1).Op(operation).Local(CilOperation.LoadArgument, 1).Op(CilOperation.LoadInt32, 3)
            .Op(CilOperation.Multiply).Local(CilOperation.StoreArgument, 1).Local(CilOperation.StoreArgument, 2),
        _ => Operands(operands).Op(operation).Local(CilOperation.StoreLocal, 2),
    };

    private static CilBuilder Operands(string operands) => operands switch
    {
        "local + constant" => new CilBuilder().Local(CilOperation.LoadLocal, 2).Op(CilOperation.LoadInt32, 1),
        "constant + local" => new CilBuilder().Op(CilOperation.LoadInt32, 1).Local(CilOperation.LoadLocal, 2),
        "local + local" => new CilBuilder().Local(CilOperation.LoadLocal, 2).Local(CilOperation.LoadLocal, 3),
        "argument + constant" => new CilBuilder().Local(CilOperation.LoadArgument, 2).Op(CilOperation.LoadInt32, 1),
        "constant + argument" => new CilBuilder().Op(CilOperation.LoadInt32, 1).Local(CilOperation.LoadArgument, 2),
        "address + constant" => new CilBuilder().Local(CilOperation.LoadLocalAddress, 2).Op(CilOperation.LoadInt32, 1),
        "constant + constant" => new CilBuilder().Op(CilOperation.LoadInt32, 1).Op(CilOperation.LoadInt32, 1),
        _ => throw new ArgumentOutOfRangeException(nameof(operands)),
    };

    // The code's producers from its entry stacks, counted for straight code of loads and constants (one pushed),
    // arithmetic (two in, one out) and stores (one in).
    private static StackSlotProducers Producers(CilBuilder code)
    {
        var body = LoopFixture.Body(code);
        var stacks = new Dictionary<int, ImmutableArray<CliValueKind>>();
        var depth = 0;
        foreach (var instruction in body.Instructions)
        {
            stacks[instruction.Offset] = [.. Enumerable.Repeat(CliValueKind.I4, depth)];
            depth += instruction.Operation is CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply or
                CilOperation.StoreLocal or CilOperation.StoreArgument ? -1 : 1;
        }
        return new(body, stacks);
    }

    // Reads every slot instruction as a store.
    private sealed class Stores : ISlotAccessReader
    {
        public SlotAccess? Read(CilInstruction instruction) => new SlotAccess((false, 2), SlotAccessKind.Store);
    }

    private sealed class Pairs(OperandPair? answer) : IOperandPairReader
    {
        public List<(int Start, int Last)> Asked { get; } = [];

        public OperandPair? Read(ImmutableArray<CilInstruction> instructions, int start, int last)
        {
            Asked.Add((start, last));
            return answer;
        }
    }

    // Reads the given value at every ldc.i4 of the code, and nothing elsewhere.
    private sealed class Constants(ImmutableArray<CilInstruction> code, long value) : IIntegerConstantReader
    {
        public IntegerConstant? Read(ImmutableArray<CilInstruction> instructions, int last) =>
            code[last].Operation == CilOperation.LoadInt32 ? new IntegerConstant(value, CliValueKind.I4, last) : null;
    }
}
