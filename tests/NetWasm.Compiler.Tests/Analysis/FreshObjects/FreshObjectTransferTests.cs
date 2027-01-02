// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshObjectTransferTests
{
    // Records the step it is asked for, and leaves a mark on the stack.
    private sealed class Steps : IFreshObjectCreator, IFreshFieldStateReader, IFreshFieldWriter, IFreshSlotReader, IFreshSlotWriter
    {
        public List<string> Asked { get; } = [];

        public FreshObjectState Create(FreshObjectMethod method, FreshObjectState state, CilInstruction creation) => Marked("create", state);

        public FreshValue? Read(FreshObjectState state, CilInstruction load)
        {
            Asked.Add("read");
            return Number(42);
        }

        public FreshObjectState Write(FreshObjectMethod method, FreshObjectState state, CilInstruction store) => Marked("field", state);

        public FreshObjectState Read(FreshObjectMethod method, FreshObjectState state, Slot slot) => Marked($"read {slot}", state);

        public FreshObjectState Write(FreshObjectMethod method, FreshObjectState state, Slot slot) => Marked($"slot {slot}", state);

        private FreshObjectState Marked(string step, FreshObjectState state)
        {
            Asked.Add(step);
            return state with { Stack = state.Stack.Push(Number(99)) };
        }
    }

    private readonly Steps _steps = new();

    private FreshObjectTransfer Transfer() => new(new SlotAccessReader(), new StackEffectResolver(new OperandMethodResolver()), _steps, _steps, _steps, _steps, _steps,
        new FreshObjectDropper());

    private string Step(FreshObjectState state, CilOperation operation, CilOperand? operand = null) =>
        Transfer().Step(Method(), state, new(5, 6, operation, operand ?? new CilOperand.None())).Text();

    [Fact]
    public void ConstantsAndDuplicatesArePushed()
    {
        Assert.Equal("7", Step(State(), CilOperation.LoadInt32, new CilOperand.ConstantI4(7)));
        Assert.Equal("7L", Step(State(), CilOperation.LoadInt64, new CilOperand.ConstantI8(7)));
        Assert.Equal("null", Step(State(), CilOperation.LoadNull));
        Assert.Equal("o1 o1 o1{}", Step(State(Object(1)).With(1), CilOperation.Duplicate));
        Assert.Empty(_steps.Asked);
    }

    [Fact]
    public void ObjectsFieldsAndSlotsAreTheirActors()
    {
        Assert.Equal("0 99", Step(State(Zero), CilOperation.NewObject));
        Assert.Equal("0 42", Step(State(Zero, Local(1)), CilOperation.LoadField));
        Assert.Equal("0 99", Step(State(Zero), CilOperation.StoreField));
        Assert.Equal("0 99", Step(State(Zero), CilOperation.StoreLocal, new CilOperand.Index(2)));
        Assert.Equal("0 99", Step(State(Zero), CilOperation.StoreArgument, new CilOperand.Index(2)));
        Assert.Equal("0 99", Step(State(Zero), CilOperation.LoadLocal, new CilOperand.Index(2)));
        Assert.Equal("0 99", Step(State(Zero), CilOperation.LoadArgument, new CilOperand.Index(2)));
        Assert.Equal(["create", "read", "field", "slot (False, 2)", "slot (True, 2)", "read (False, 2)", "read (True, 2)"], _steps.Asked);
    }

    // What takes an object's reference may keep it.
    [Theory]
    [InlineData(CilOperation.LoadFieldAddress, "0 ? o2{}")]
    [InlineData(CilOperation.Throw, "0 o2{}")]
    [InlineData(CilOperation.CastClass, "0 ? o2{}")]
    [InlineData(CilOperation.IsInstance, "0 ? o2{}")]
    [InlineData(CilOperation.StoreStaticField, "0 o2{}")]
    public void AUseNotFollowedLetsTheObjectGo(CilOperation operation, string expected) =>
        Assert.Equal(expected, Step(State(Zero, Object(1)).With(1).With(2), operation));

    [Fact]
    public void ACallLetsItsArgumentsGo()
    {
        var call = new CilOperand.MethodInstance(ObjectReplacementFixtures.Method(1, "Use", isStatic: true, Pair, Reference, Int32));

        Assert.Equal("o3 o2{} o3{}", Step(State(Object(3), Object(1), Zero).With(1).With(2).With(3), CilOperation.Call, call));
        // One that is not resolved may take any of the stack.
        Assert.Equal("o2{}", Step(State(Object(3), Object(1), Zero).With(1).With(2).With(3), CilOperation.Call));
    }

    [Theory]
    [InlineData(CilOperation.Pop, "0 l0=o1 o1{}")]
    [InlineData(CilOperation.BranchIfTrue, "0 l0=o1 o1{}")]
    [InlineData(CilOperation.BranchIfFalse, "0 l0=o1 o1{}")]
    [InlineData(CilOperation.CompareEqual, "? l0=o1 o1{}")]
    [InlineData(CilOperation.CompareGreaterThanUnsigned, "? l0=o1 o1{}")]
    [InlineData(CilOperation.BranchIfEqual, "l0=o1 o1{}")]
    [InlineData(CilOperation.BranchIfNotEqual, "l0=o1 o1{}")]
    public void AUseThatOnlyLooksKeepsIt(CilOperation operation, string expected) =>
        Assert.Equal(expected, Step(State(Zero, Object(1)).In(1, (false, 0)).With(1), operation));

    // A store after the branch still finds its object below the values compared.
    [Theory]
    [InlineData(CilOperation.Branch, "o1 0 0 l0=o1 o1{}")]
    [InlineData(CilOperation.BranchIfEqual, "o1 l0=o1 o1{}")]
    [InlineData(CilOperation.BranchIfNotEqual, "o1 l0=o1 o1{}")]
    [InlineData(CilOperation.BranchIfLessThanSigned, "o1 l0=o1 o1{}")]
    [InlineData(CilOperation.BranchIfTrue, "o1 0 l0=o1 o1{}")]
    public void ABranchTakesOnlyItsOperands(CilOperation operation, string expected) =>
        Assert.Equal(expected, Step(State(Object(1), Zero, Zero).In(1, (false, 0)).With(1), operation));

    // One object is compared, and the other, which a store after the branch writes, waits below it.
    [Theory]
    [InlineData(CilOperation.BranchIfEqual)]
    [InlineData(CilOperation.BranchIfNotEqual)]
    public void AComparedObjectAndTheOneBelowItAreKept(CilOperation operation) =>
        Assert.Equal("o1 o1{} o2{}", Step(State(Object(1), Object(2), Zero).With(1).With(2), operation));

    [Fact]
    public void ALeaveEmptiesTheStack() =>
        Assert.Equal("l0=o1 o1{}", Step(State(Zero, Object(1)).In(1, (false, 0)).With(1), CilOperation.Leave));

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        var (slots, effects, dropper) = (new SlotAccessReader(), new StackEffectResolver(new OperandMethodResolver()), new FreshObjectDropper());
        Assert.Throws<ArgumentNullException>(() => new FreshObjectTransfer(null!, effects, _steps, _steps, _steps, _steps, _steps, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshObjectTransfer(slots, null!, _steps, _steps, _steps, _steps, _steps, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshObjectTransfer(slots, effects, null!, _steps, _steps, _steps, _steps, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshObjectTransfer(slots, effects, _steps, null!, _steps, _steps, _steps, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshObjectTransfer(slots, effects, _steps, _steps, null!, _steps, _steps, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshObjectTransfer(slots, effects, _steps, _steps, _steps, null!, _steps, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshObjectTransfer(slots, effects, _steps, _steps, _steps, _steps, null!, dropper));
        Assert.Throws<ArgumentNullException>(() => new FreshObjectTransfer(slots, effects, _steps, _steps, _steps, _steps, _steps, null!));
        var nop = new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None());
        Assert.Throws<ArgumentNullException>(() => Transfer().Step(null!, State(), nop));
        Assert.Throws<ArgumentNullException>(() => Transfer().Step(Method(), null!, nop));
        Assert.Throws<ArgumentNullException>(() => Transfer().Step(Method(), State(), null!));
    }
}
