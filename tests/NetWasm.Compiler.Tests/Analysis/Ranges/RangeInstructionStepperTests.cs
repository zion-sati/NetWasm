// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class RangeInstructionStepperTests
{
    private sealed class Effects(int? pops = null, int pushes = 0) : IStackEffectResolver
    {
        public (int Pops, int Pushes)? Resolve(CilInstruction instruction) => pops is { } taken ? (taken, pushes) : null;
    }

    private sealed class Declared(IntegerRange? range = null) : IDeclaredValueRanges
    {
        public IntegerRange? Of(CilMethodBody body, CilInstruction instruction) => range;
    }

    private sealed class Rules(IntegerRange? computed = null, RangeValue? kept = null, ComparisonTest? test = null, SlotSum? sum = null)
        : IRangeCalculator, IIdentityOperandReader, IComparisonTestReader, ISlotSumReader
    {
        public IntegerRange? Calculate(CilInstruction instruction, ImmutableList<RangeValue>.Builder stack, CliValueKind kind,
            ValidatedControlFlowGraph controlFlow)
        {
            if (computed is not null) stack.Clear();
            return computed;
        }

        public RangeValue? Read(CilOperation operation, ImmutableList<RangeValue>.Builder stack) => kept;

        ComparisonTest? IComparisonTestReader.Read(CilOperation operation, ImmutableList<RangeValue>.Builder stack) => test;

        SlotSum? ISlotSumReader.Read(CilOperation operation, ImmutableList<RangeValue>.Builder stack, CliValueKind kind) => sum;
    }

    private static RangeInstructionStepper Stepper(Effects? effects = null, Declared? declared = null, Rules? rules = null)
    {
        rules ??= new Rules();
        return new(effects ?? new Effects(), declared ?? new Declared(), rules, rules, rules, rules);
    }

    // int32 argument and int32 local; an instruction under test at index 2 of a method that pushes two constants first.
    private static readonly ValidatedControlFlowGraph Graph2 = Validated(Body([IntType], [IntType],
        Code(CilOperation.LoadLocal, 0), Code(CilOperation.LoadArgument, 0), Code(CilOperation.Add),
        Code(CilOperation.StoreLocal, 0), Code(CilOperation.Return)));

    private static readonly RangeSlotPlan Plan = new(1, [R(0, 100), R(0, 100)]);

    private static (RangeSlots Slots, ImmutableList<RangeValue>.Builder Stack) Step(RangeInstructionStepper stepper,
        CilInstruction instruction, RangeSlots? slots = null, RangeSlotPlan? plan = null, params RangeValue[] stack)
    {
        var changed = new RangeSlotsBuilder(slots ?? [R(1, 2), R(3, 4)]);
        var builder = Stack(stack);
        stepper.Step(instruction, changed, builder, Graph2, plan ?? Plan);
        return (changed.Slots, builder);
    }

    private static CilInstruction Instruction(int index) => Graph2.Graph.MethodBody.Instructions[index];

    [Theory]
    [InlineData(CilOperation.Nop)]
    [InlineData(CilOperation.Constrained)]
    [InlineData(CilOperation.Readonly)]
    [InlineData(CilOperation.Volatile)]
    [InlineData(CilOperation.Unaligned)]
    public void PrefixesChangeNothing(CilOperation operation) =>
        Assert.Equal("[5,5]@-1", Show(Step(Stepper(), At(0, operation), stack: Value(5, 5)).Stack));

    [Fact]
    public void AConstantPushesItsOwnValue()
    {
        Assert.Equal("[7,7]@-1", Show(Step(Stepper(), At(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(7))).Stack));
        Assert.Equal("[9,9]@-1", Show(Step(Stepper(), At(0, CilOperation.LoadInt64, new CilOperand.ConstantI8(9))).Stack));
    }

    [Fact]
    public void ALoadPushesTheSlotsRangeAndRemembersTheSlot()
    {
        // The local is slot 1, after the one argument.
        Assert.Equal("[3,4]@1", Show(Step(Stepper(), Instruction(0)).Stack));
        Assert.Equal("[1,2]@0", Show(Step(Stepper(), Instruction(1)).Stack));
    }

    [Fact]
    public void AnUnfollowedSlotLoadsItsDeclaredValuesOrItsKinds()
    {
        Assert.Equal("[0,7]@1", Show(Step(Stepper(declared: new(R(0, 7))), Instruction(0), slots: [null, null]).Stack));
        Assert.Equal("[-2147483648,2147483647]@1", Show(Step(Stepper(), Instruction(0), slots: [null, null]).Stack));
    }

    [Fact]
    public void AStoreKeepsAValueItsSlotHoldsAndForgetsWhereTheStacksValuesCameFrom()
    {
        var test = new ComparisonTest(RangeComparison.Less, Value(0, 1, slot: 1), Value(2, 2));
        var other = new ComparisonTest(RangeComparison.Less, Value(0, 1), Value(2, 2, slot: 1));
        var neither = new ComparisonTest(RangeComparison.Less, Value(0, 1, slot: 0), Value(2, 2));

        var (slots, stack) = Step(Stepper(), Instruction(3), stack:
            [Value(0, 1, slot: 1, neither), Value(0, 1, slot: 0, test), Value(1, 1, test: other), Value(10, 20)]);

        Assert.Equal("[1,2] [10,20]", Show(slots));
        Assert.Equal("[0,1]@-1 [0,1]@0 [1,1]@-1", Show(stack));
        Assert.Equal([neither, null, null], stack.Select(value => value.Test));
    }

    [Fact]
    public void AStoreOfAValueItsSlotCannotHoldLeavesAnyOfTheSlots()
    {
        Assert.Equal("[1,2] [0,100]", Show(Step(Stepper(), Instruction(3), stack: Value(0, 500)).Slots));
        Assert.Equal("[1,2] [0,100]", Show(Step(Stepper(), Instruction(3), stack: new RangeValue(null, -1)).Slots));
        Assert.Equal("[1,2] [3,4]", Show(Step(Stepper(), Instruction(3), plan: new(1, [null, null]), stack: Value(5, 5)).Slots));
    }

    [Fact]
    public void AComputedValueCarriesTheSumItIs()
    {
        var (_, stack) = Step(Stepper(rules: new(computed: R(4, 5), sum: new(1, 1))), Instruction(2), stack: [Value(1, 1), Value(2, 2)]);

        Assert.Equal(new SlotSum(1, 1), stack[0].Sum);
    }

    // Slot 1 is the local stored to.
    [Fact]
    public void AStoredSumIsKnownOfItsSlotWhileTheValueFits()
    {
        Assert.Equal(new SlotSum(0, 3), Stored(Value(4, 5) with { Sum = new(0, 3) })[1]);
        // The slot, a narrow one, holds something else of a value that does not fit.
        Assert.Null(Stored(Value(4, 500) with { Sum = new(0, 3) })[1]);
        // The value a slot had before is not the one it has now.
        Assert.Null(Stored(Value(4, 5) with { Sum = new(1, 1) })[1]);

        static SlotSums Stored(RangeValue value)
        {
            var slots = new RangeSlotsBuilder([R(1, 2), R(3, 4)]);
            Stepper().Step(Instruction(3), slots, Stack(value), Graph2, Plan);
            return slots.Sums;
        }
    }

    [Fact]
    public void AStoreForgetsTheSumsOfItsSlotStillOnTheStack()
    {
        var compared = new ComparisonTest(RangeComparison.Less, Value(0, 1) with { Sum = new(1, 5) }, Value(2, 2));

        var (_, stack) = Step(Stepper(), Instruction(3), stack:
            [Value(0, 1) with { Sum = new(1, 5) }, Value(0, 1) with { Sum = new(0, 5) }, Value(0, 1, test: compared), Value(10, 20)]);

        Assert.Equal([null, new SlotSum(0, 5), null], stack.Select(value => value.Sum));
        Assert.Null(stack[2].Test);
    }

    [Fact]
    public void ADuplicateCopiesTheTop() =>
        Assert.Equal("[5,5]@1 [5,5]@1", Show(Step(Stepper(), At(0, CilOperation.Duplicate), stack: Value(5, 5, slot: 1)).Stack));

    [Fact]
    public void AnIdentityLeavesItsOperandAndAComputedValueCarriesItsTest()
    {
        var test = new ComparisonTest(RangeComparison.Equal, Value(1, 1), Value(2, 2));

        var kept = Step(Stepper(rules: new(kept: Value(8, 8, slot: 0))), Instruction(2), stack: [Value(1, 1), Value(2, 2)]);
        var computed = Step(Stepper(rules: new(computed: R(0, 1), test: test)), Instruction(2), stack: [Value(1, 1), Value(2, 2)]);

        Assert.Equal("[8,8]@0", Show(kept.Stack));
        Assert.Equal("[0,1]@-1", Show(computed.Stack));
        Assert.Same(test, computed.Stack[0].Test);
    }

    [Fact]
    public void AnythingElsePopsAndPushesValuesOfTheirTypes()
    {
        var popped = Step(Stepper(new Effects(pops: 2)), Instruction(2), stack: [Value(9, 9), Value(1, 1), Value(2, 2)]);
        var pushed = Step(Stepper(new Effects(pops: 1, pushes: 1)), Instruction(2), stack: Value(1, 1));
        var declared = Step(Stepper(new Effects(pops: 0, pushes: 1), new(R(0, 255))), Instruction(2));

        Assert.Equal("[9,9]@-1", Show(popped.Stack));
        Assert.Equal("[-2147483648,2147483647]@-1", Show(pushed.Stack));
        Assert.Equal("[0,255]@-1", Show(declared.Stack));
    }

    [Fact]
    public void AnUnknownEffectLeavesTheNextInstructionsStack()
    {
        Assert.Equal("[-2147483648,2147483647]@-1", Show(Step(Stepper(), Instruction(2), stack: [Value(1, 1), Value(2, 2)]).Stack));
        // The method's last instruction has no next one.
        Assert.Equal("", Show(Step(Stepper(), Instruction(4), stack: Value(1, 1)).Stack));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var rules = new Rules();
        var (effects, declared) = (new Effects(), new Declared());
        Assert.Throws<ArgumentNullException>(() => new RangeInstructionStepper(null!, declared, rules, rules, rules, rules));
        Assert.Throws<ArgumentNullException>(() => new RangeInstructionStepper(effects, null!, rules, rules, rules, rules));
        Assert.Throws<ArgumentNullException>(() => new RangeInstructionStepper(effects, declared, null!, rules, rules, rules));
        Assert.Throws<ArgumentNullException>(() => new RangeInstructionStepper(effects, declared, rules, null!, rules, rules));
        Assert.Throws<ArgumentNullException>(() => new RangeInstructionStepper(effects, declared, rules, rules, null!, rules));
        Assert.Throws<ArgumentNullException>(() => new RangeInstructionStepper(effects, declared, rules, rules, rules, null!));
    }
}
