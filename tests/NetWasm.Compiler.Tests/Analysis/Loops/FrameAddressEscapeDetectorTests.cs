// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

// An address of an argument or a local escapes unless every instruction that takes it, on every path, reads through
// it, pops it, copies it or takes a field's address of it, or for a local's address, clears or writes through it as the
// store's target. Each shape is a static void method of two int parameters, with an int local, an int-reference local
// and a Holder local, its instructions numbered in order and a branch naming its target's index.
public sealed class FrameAddressEscapeDetectorTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity Holder = CliTypeIdentity.Named(Assembly, "Fixture", "Holder", isValueType: true);
    private static readonly CliTypeIdentity Int32Reference = CliTypeIdentity.ManagedByReference(Int32);
    private static readonly CliTypeIdentity HolderReference = CliTypeIdentity.ManagedByReference(Holder);
    // Int32's own field, as a read of an int through its address names it.
    private static readonly CilOperand IntValue = Field(0x04000001, "m_value", Int32, Int32);
    private static readonly CilOperand HolderValue = Field(0x04000002, "Value", Holder, Int32);
    private static readonly CilOperand HolderTarget = Field(0x04000003, "Target", Holder, Int32Reference);
    private static readonly CilOperand HolderSelf = Field(0x04000004, "Self", Holder, HolderReference);
    // Reads through an address it is given.
    private static readonly MethodDefinitionModel Peek = Method(0x06000002, CliValueKind.I4, CliValueKind.ManagedAddress);

    [Theory]
    [InlineData("no addresses")]
    [InlineData("field read")]
    [InlineData("field reads of a copy")]
    [InlineData("field address read")]
    [InlineData("nop between")]
    [InlineData("address popped")]
    [InlineData("local cleared")]
    [InlineData("local field written")]
    [InlineData("local field address written")]
    [InlineData("local stored whole")]
    [InlineData("carried across branches")]
    [InlineData("unreachable escape")]
    public void AnAddressReadThroughOrWrittenThroughAsALocalDoesNotEscape(string shape) =>
        Assert.False(Detector().Detects(Validated(Shape(shape))));

    [Theory]
    [InlineData("passed to a call")]
    [InlineData("stored to a local")]
    [InlineData("argument cleared")]
    [InlineData("argument field written")]
    [InlineData("argument field address written")]
    [InlineData("field address stored to a local")]
    [InlineData("stored as a value")]
    [InlineData("stored into itself")]
    [InlineData("copy stored to a local")]
    [InlineData("addresses meet at a join")]
    [InlineData("a loop brings another address")]
    public void AnAddressTakenAnyOtherWayEscapes(string shape) =>
        Assert.True(Detector().Detects(Validated(Shape(shape))));

    // The detector follows the use classifier: one that lets every address escape makes a field read escape.
    [Fact]
    public void TheUseClassifierDecides() =>
        Assert.True(new FrameAddressEscapeDetector(new StackValueOriginAnalysis(), new EveryUseEscapes())
            .Detects(Validated(Shape("field read"))));

    private sealed class EveryUseEscapes : IFrameAddressUseClassifier
    {
        public FrameAddressUse Classify(CilInstruction consumer, int depth) => FrameAddressUse.Escapes;
    }

    [Fact]
    public void RequiresItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new FrameAddressEscapeDetector(null!, new FrameAddressUseClassifier()));
        Assert.Throws<ArgumentNullException>(() => new FrameAddressEscapeDetector(new StackValueOriginAnalysis(), null!));
        Assert.Throws<ArgumentNullException>(() => Detector().Detects(null!));
    }

    private static CilInstruction[] Shape(string shape) => shape switch
    {
        "no addresses" => [Int(1), Op(CilOperation.Pop), Op(CilOperation.Return)],
        "field read" => [Argument(0), With(CilOperation.LoadField, IntValue), Op(CilOperation.Pop), Op(CilOperation.Return)],
        "field reads of a copy" =>
        [
            Argument(0), Op(CilOperation.Duplicate), With(CilOperation.LoadField, IntValue), Op(CilOperation.Pop),
            With(CilOperation.LoadField, IntValue), Op(CilOperation.Pop), Op(CilOperation.Return),
        ],
        "field address read" =>
        [
            Argument(0), With(CilOperation.LoadFieldAddress, IntValue), Typed(CilOperation.LoadObject, Int32),
            Op(CilOperation.Pop), Op(CilOperation.Return),
        ],
        "nop between" =>
            [Argument(0), Op(CilOperation.Nop), With(CilOperation.LoadField, IntValue), Op(CilOperation.Pop), Op(CilOperation.Return)],
        "address popped" => [Local(0), Op(CilOperation.Pop), Op(CilOperation.Return)],
        "local cleared" => [Local(0), Typed(CilOperation.InitializeObject, Int32), Op(CilOperation.Return)],
        "local field written" => [Local(2), Int(1), With(CilOperation.StoreField, HolderValue), Op(CilOperation.Return)],
        "local field address written" =>
        [
            Local(2), With(CilOperation.LoadFieldAddress, HolderValue), Int(1), Typed(CilOperation.StoreObject, Int32),
            Op(CilOperation.Return),
        ],
        "local stored whole" => [Local(0), Int(1), Typed(CilOperation.StoreObject, Int32), Op(CilOperation.Return)],
        // holder.Value = a != 0 ? 2 : 1, the address under the branches until the store takes it.
        "carried across branches" =>
        [
            Local(2), Index(CilOperation.LoadArgument, 0), Branch(CilOperation.BranchIfTrue, 5), Int(1), Branch(CilOperation.Branch, 6),
            Int(2), With(CilOperation.StoreField, HolderValue), Op(CilOperation.Return),
        ],
        // No path reaches the store after the return.
        "unreachable escape" => [Op(CilOperation.Return), Local(0), Index(CilOperation.StoreLocal, 1), Op(CilOperation.Return)],
        "passed to a call" =>
        [
            Argument(0), new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(new(Peek, Holder, [], Peek.Signature))),
            Op(CilOperation.Pop), Op(CilOperation.Return),
        ],
        "stored to a local" => [Local(0), Index(CilOperation.StoreLocal, 1), Op(CilOperation.Return)],
        "argument cleared" => [Argument(0), Typed(CilOperation.InitializeObject, Int32), Op(CilOperation.Return)],
        "argument field written" => [Argument(0), Int(1), With(CilOperation.StoreField, IntValue), Op(CilOperation.Return)],
        "argument field address written" =>
        [
            Argument(0), With(CilOperation.LoadFieldAddress, IntValue), Int(1), Typed(CilOperation.StoreObject, Int32),
            Op(CilOperation.Return),
        ],
        "field address stored to a local" =>
            [Local(2), With(CilOperation.LoadFieldAddress, HolderValue), Index(CilOperation.StoreLocal, 1), Op(CilOperation.Return)],
        "stored as a value" => [Local(2), Local(0), With(CilOperation.StoreField, HolderTarget), Op(CilOperation.Return)],
        // holder.Self = ref holder: the copy is both the store's target and the value it stores.
        "stored into itself" =>
            [Local(2), Op(CilOperation.Duplicate), With(CilOperation.StoreField, HolderSelf), Op(CilOperation.Return)],
        "copy stored to a local" =>
        [
            Local(0), Op(CilOperation.Duplicate), With(CilOperation.LoadField, IntValue), Op(CilOperation.Pop),
            Index(CilOperation.StoreLocal, 1), Op(CilOperation.Return),
        ],
        // A local's address on one path and an argument's on the other meet where the field read takes them.
        "addresses meet at a join" =>
        [
            Index(CilOperation.LoadArgument, 0), Branch(CilOperation.BranchIfTrue, 4), Local(0), Branch(CilOperation.Branch, 5),
            Argument(0), With(CilOperation.LoadField, IntValue), Op(CilOperation.Pop), Op(CilOperation.Return),
        ],
        // The loop's head meets the address pushed before the loop and the one each iteration pushes.
        "a loop brings another address" =>
        [
            Local(0), Op(CilOperation.Nop), Op(CilOperation.Pop), Local(0), Index(CilOperation.LoadArgument, 0),
            Branch(CilOperation.BranchIfTrue, 1), Op(CilOperation.Pop), Op(CilOperation.Return),
        ],
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    private static FrameAddressEscapeDetector Detector() => new(new StackValueOriginAnalysis(), new FrameAddressUseClassifier());

    // The shape's body, numbered in order, as the stack validator types it.
    private static ValidatedControlFlowGraph Validated(CilInstruction[] instructions)
    {
        var body = new CilMethodBody(Method(0x06000001, CliValueKind.Void, CliValueKind.I4, CliValueKind.I4), 4,
            [CliValueKind.I4, CliValueKind.ManagedAddress, CliValueKind.ValueType],
            [.. instructions.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })])
        {
            LocalSignatureTypes = [Int32, Int32Reference, Holder],
        };
        var program = new Program();
        return new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program)
            .Validate(new ControlFlowGraphBuilderFactory().Create().Build(body));
    }

    private static MethodDefinitionModel Method(int token, CliValueKind returnType, params CliValueKind[] parameters) =>
        new(new(Assembly, token), new(Assembly, 0x02000001), "F", true, MethodSignatureModel.Create(returnType, parameters), 0);

    private static CilOperand.FieldInstance Field(int token, string name, CliTypeIdentity owner, CliTypeIdentity type) =>
        new(new FieldInstanceModel(
            new FieldDefinitionModel(new(Assembly, token), new(Assembly, 0x02000002), name, type.StackKind, false) { SignatureType = type },
            owner, type));

    private static CilInstruction Op(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private static CilInstruction With(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);

    private static CilInstruction Typed(CilOperation operation, CliTypeIdentity type) =>
        new(0, 1, operation, new CilOperand.TypeIdentity(type));

    private static CilInstruction Index(CilOperation operation, int index) => new(0, 1, operation, new CilOperand.Index(index));

    private static CilInstruction Argument(int index) => Index(CilOperation.LoadArgumentAddress, index);

    private static CilInstruction Local(int index) => Index(CilOperation.LoadLocalAddress, index);

    private static CilInstruction Int(int value) => new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction Branch(CilOperation operation, int target) =>
        new(0, 1, operation, new CilOperand.BranchTarget(target));

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
