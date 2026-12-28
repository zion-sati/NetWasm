// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static ConstructorBlockStateFixture;
using static InstanceConstructorStepTests;
using static NonNullTestSupport;

// The instructions a method that creates objects reads its own way; the rest are the constructor step's.
public sealed class CreatedObjectStepTests
{
    private static readonly MethodInstanceModel Creation = ((CilOperand.MethodInstance)Create(Owner).Operand!).Value;
    private static readonly CilInstruction Creating = Instruction(CilOperation.NewObject, new CilOperand.MethodInstance(Creation));

    // Argument 0 is a constructor's object, and here an object like any other.
    [Fact]
    public void AnArgumentIsAnotherObject()
    {
        var state = State(new bool[2]);
        Assert.True(Step().Read(Instruction(CilOperation.LoadArgument, new CilOperand.Index(0)), null, state));
        Assert.Equal([ConstructorValue.Other], state.Stack);
    }

    // Only the created type's fields are not set.
    [Fact]
    public void ACreationGivesAnObjectWithNoFieldSet()
    {
        var failures = new bool[2];
        var state = State(failures, stored: [true, true], stack: [ConstructorValue.Other]);
        Assert.True(Step().Read(Creating, Creation, state));
        Assert.Equal([ConstructorValue.Other, ConstructorValue.This], state.Stack);
        Assert.Equal([false, true], state.Stored);
        Assert.Equal([false, false], failures);
    }

    // The older object's field not set yet can be found so from now on, and nothing tells its stores from the new one's.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnOlderObjectStillHeldIsSeenAtACreation(bool inLocal)
    {
        var failures = new bool[2];
        var state = State(failures, stored: [true, false], stack: inLocal ? [ConstructorValue.Other] : [ConstructorValue.This]);
        if (inLocal) state.Locals[1] = ConstructorValue.This;
        Step().Read(Creating, Creation, state);
        Assert.Equal([false, true], failures);
        Assert.Equal(ConstructorValue.MaybeThis, inLocal ? state.Locals[1] : state.Stack[0]);
        Assert.Equal(ConstructorValue.This, state.Stack[^1]);
    }

    [Theory]
    [InlineData((int)ConstructorValue.This, true)]
    [InlineData((int)ConstructorValue.MaybeThis, true)]
    [InlineData((int)ConstructorValue.Other, false)]
    public void AReturnShowsTheObjectItReturns(int returned, bool shown)
    {
        var failures = new bool[2];
        Assert.True(Step().Read(Instruction(CilOperation.Return, new CilOperand.None()), null, State(failures, stack: [(ConstructorValue)returned])));
        Assert.Equal([shown, shown], failures);
        var nothing = new bool[2];
        Assert.True(Step().Read(Instruction(CilOperation.Return, new CilOperand.None()), null, State(nothing)));
        Assert.Equal([false, false], nothing);
    }

    [Fact]
    public void APopShowsNothing()
    {
        var failures = new bool[2];
        var state = State(failures, stack: [ConstructorValue.Other, ConstructorValue.This]);
        Assert.True(Step().Read(Instruction(CilOperation.Pop, new CilOperand.None()), null, state));
        Assert.Equal([ConstructorValue.Other], state.Stack);
        Assert.Equal([false, false], failures);
    }

    // A newobj of a constructor too.
    [Fact]
    public void AnythingElseIsReadAsInAConstructor()
    {
        var constructor = new Recording();
        var state = State(new bool[2]);
        var construction = Instruction(CilOperation.NewObject, new CilOperand.None());
        var step = new CreatedObjectStep(constructor, new Constructed(), Escapes);
        Assert.False(step.Read(construction, Set, state));
        Assert.True(step.Read(Instruction(CilOperation.Throw, new CilOperand.None()), null, state));
        Assert.Equal([(CilOperation.NewObject, Set), (CilOperation.Throw, null)], constructor.Asked);
    }

    [Fact]
    public void AMissingArgumentFails()
    {
        Assert.Throws<ArgumentNullException>(() => Step().Read(null!, null, State(null)));
        Assert.Throws<ArgumentNullException>(() => Step().Read(Creating, Creation, null!));
    }

    private static readonly MethodInstanceModel Set = Method(9, returns: Void);
    private static readonly ConstructorEscapeRecorder Escapes = new(new UnsetFieldFailer());

    private static CreatedObjectStep Step() => new(new Recording(), new Constructed(), Escapes);

    private sealed class Recording : IConstructorInstructionStep
    {
        public List<(CilOperation, MethodInstanceModel?)> Asked { get; } = [];

        public bool Read(CilInstruction instruction, MethodInstanceModel? callee, ConstructorBlockState state)
        {
            Asked.Add((instruction.Operation, callee));
            return instruction.Operation == CilOperation.Throw;
        }
    }

    // An object of the created type holds the first field.
    private sealed class Constructed : IBaseConstructedFieldReader
    {
        public IEnumerable<EntityKey> Read(MethodInstanceModel baseConstructor, IEnumerable<EntityKey> fields) =>
            baseConstructor == Creation ? fields.Where(static field => field == First) : [];
    }
}
