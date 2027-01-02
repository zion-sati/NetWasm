// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests;

public sealed class NullableUnboxExpanderTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Boolean = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Named(Assembly, "System", "Object", isValueType: false);
    private static readonly CliTypeIdentity Nullable = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "System", "Nullable`1", true), [Int32]);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Test", "Pair", true);
    private static readonly CliTypeIdentity NullablePair = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "System", "Nullable`1", true), [Pair]);
    private static readonly CliTypeIdentity NullableVector = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "System", "Nullable`1", true), [CliTypeIdentity.FromStackKind(CliValueKind.V128)]);
    private static readonly FieldInstanceModel HasValue = Field(0x04000001, "hasValue", CliValueKind.I4, Boolean);
    private static readonly FieldInstanceModel Value = Field(0x04000002, "value", CliValueKind.I4, Int32);

    // (int?)o stored to a local: the unbox becomes the Nullable built in a local of its own, field by field, the value
    // read by castclass and unbox.any of int, or left the default for a null object.
    [Fact]
    public void AnUnboxedNullableIsBuiltFieldByFieldInALocal()
    {
        var body = Body(code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.UnboxAny, new CilOperand.TypeIdentity(Nullable))
            .Local(CilOperation.StoreLocal, 0).Op(CilOperation.LoadInt32, 0).Return());

        var rewritten = Expander().Rewrite(body, static _ => true, out var expanded);

        Assert.Equal([(1, 1, (int?)null)], expanded);
        Assert.Equal([CliValueKind.ValueType, CliValueKind.ValueType, CliValueKind.I4], rewritten.Locals);
        Assert.Equal([Nullable, Nullable, Int32], rewritten.LocalSignatureTypes);
        Assert.Equal(body.MaxStack + 1, rewritten.MaxStack);
        var code = rewritten.Instructions;
        Assert.Equal(
        [
            CilOperation.LoadArgument,
            CilOperation.LoadLocalAddress, CilOperation.InitializeObject, CilOperation.Duplicate, CilOperation.BranchIfFalse,
            CilOperation.CastClass, CilOperation.UnboxAny, CilOperation.StoreLocal,
            CilOperation.LoadLocalAddress, CilOperation.LoadLocal, CilOperation.StoreField,
            CilOperation.LoadLocalAddress, CilOperation.LoadInt32, CilOperation.StoreField, CilOperation.Branch,
            CilOperation.Pop, CilOperation.LoadLocal,
            CilOperation.StoreLocal, CilOperation.LoadInt32, CilOperation.Return,
        ], code.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.Index(1), code[1].Operand);
        Assert.Equal(new CilOperand.TypeIdentity(Nullable), code[2].Operand);
        Assert.Equal(new CilOperand.BranchTarget(code[15].Offset), code[4].Operand);
        Assert.Equal(new CilOperand.TypeIdentity(Int32), code[5].Operand);
        Assert.Equal(new CilOperand.TypeIdentity(Int32), code[6].Operand);
        Assert.Equal(new CilOperand.Index(2), code[7].Operand);
        Assert.Equal(new CilOperand.Index(1), code[8].Operand);
        Assert.Equal(new CilOperand.Index(2), code[9].Operand);
        Assert.Equal(new CilOperand.FieldInstance(Value), code[10].Operand);
        Assert.Equal(new CilOperand.Index(1), code[11].Operand);
        Assert.Equal(new CilOperand.ConstantI4(1), code[12].Operand);
        Assert.Equal(new CilOperand.FieldInstance(HasValue), code[13].Operand);
        Assert.Equal(new CilOperand.BranchTarget(code[16].Offset), code[14].Operand);
        Assert.Equal(new CilOperand.Index(1), code[16].Operand);
        Assert.Equal(new CilOperand.Index(0), code[17].Operand);
    }

    // A type reference to an enum has no underlying type, but the field of the nullable has it. A boxed int is no boxed enum.
    [Fact]
    public void AnEnumOfAnotherAssemblyIsCastAsWell()
    {
        var day = CliTypeIdentity.Named(Assembly, "Test", "Day", true);
        var nullable = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Assembly, "System", "Nullable`1", true), [day]);
        var body = Body(code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.UnboxAny, new CilOperand.TypeIdentity(nullable))
            .Local(CilOperation.StoreLocal, 0).Op(CilOperation.LoadInt32, 0).Return());

        var rewritten = new NullableUnboxExpander(new NullableTypeResolver(), new Shapes(nullable, value: day.WithStackStorageType(Int32)))
            .Rewrite(body, static _ => true, out var expanded);

        Assert.Equal([(1, 1, (int?)null)], expanded);
        Assert.Equal(CliValueKind.I4, rewritten.Locals[2]);
        Assert.Equal((CilOperation.CastClass, CilOperation.UnboxAny), (rewritten.Instructions[5].Operation, rewritten.Instructions[6].Operation));
    }

    // A struct's or a vector's unbox.any takes only a boxed T, as unbox.any Nullable<T> does: no castclass comes before
    // it. A struct T's local is reported with the unbox, since it must split too.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnExactValueIsReadWithoutACast(bool vector)
    {
        var nullable = vector ? NullableVector : NullablePair;
        var body = Body(code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.UnboxAny, new CilOperand.TypeIdentity(nullable))
            .Local(CilOperation.StoreLocal, 0).Op(CilOperation.LoadInt32, 0).Return());

        var rewritten = new NullableUnboxExpander(new NullableTypeResolver(), new Shapes(nullable, value: nullable.TypeArguments[0]))
            .Rewrite(body, static _ => true, out var expanded);

        Assert.Equal([(1, 1, vector ? null : 2)], expanded);
        var code = rewritten.Instructions;
        Assert.Equal(
        [
            CilOperation.LoadArgument,
            CilOperation.LoadLocalAddress, CilOperation.InitializeObject, CilOperation.Duplicate, CilOperation.BranchIfFalse,
            CilOperation.UnboxAny, CilOperation.StoreLocal,
            CilOperation.LoadLocalAddress, CilOperation.LoadLocal, CilOperation.StoreField,
            CilOperation.LoadLocalAddress, CilOperation.LoadInt32, CilOperation.StoreField, CilOperation.Branch,
            CilOperation.Pop, CilOperation.LoadLocal,
            CilOperation.StoreLocal, CilOperation.LoadInt32, CilOperation.Return,
        ], code.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.BranchTarget(code[14].Offset), code[4].Operand);
        Assert.Equal(new CilOperand.BranchTarget(code[15].Offset), code[13].Operand);
    }

    // Each unbox gets locals of its own; the stack grows by one slot however many there are.
    [Fact]
    public void EachUnboxBuildsItsOwnLocals()
    {
        var body = TwoUnboxes();

        var rewritten = Expander().Rewrite(body, static _ => true, out var expanded);

        Assert.Equal([(1, 1, (int?)null), (4, 3, null)], expanded);
        Assert.Equal([Nullable, Nullable, Int32, Nullable, Int32], rewritten.LocalSignatureTypes);
        Assert.Equal(body.MaxStack + 1, rewritten.MaxStack);
        Assert.Equal([1, 3], InitializedLocals(rewritten));
    }

    // Only the unboxes at the instructions the caller accepts are built field by field.
    [Fact]
    public void OnlyTheChosenUnboxesAreBuilt()
    {
        var body = TwoUnboxes();

        var rewritten = Expander().Rewrite(body, static index => index == 4, out var expanded);

        Assert.Equal([(4, 1, (int?)null)], expanded);
        Assert.Equal([Nullable, Nullable, Int32], rewritten.LocalSignatureTypes);
        Assert.Equal([1], InitializedLocals(rewritten));
        Assert.Equal(CilOperation.UnboxAny, rewritten.Instructions[1].Operation);
        Assert.Equal(new CilOperand.TypeIdentity(Nullable), rewritten.Instructions[1].Operand);
    }

    public static TheoryData<string> Kept() =>
        ["not a nullable", "whole shape", "declared size", "not chosen", "token"];

    // Only a Nullable<T> whose locals split is built field by field, and only where the caller chooses; any other unbox
    // stays as it is.
    [Theory]
    [MemberData(nameof(Kept))]
    public void OtherUnboxesStayAsTheyAre(string scenario)
    {
        CilOperand operand = scenario switch
        {
            "not a nullable" => new CilOperand.TypeIdentity(Int32),
            "token" => new CilOperand.Entity(new(Assembly, 0x1B000001)),
            _ => new CilOperand.TypeIdentity(Nullable),
        };
        var body = Body(code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.UnboxAny, operand)
            .Local(CilOperation.StoreLocal, 0).Op(CilOperation.LoadInt32, 0).Return());
        var expander = new NullableUnboxExpander(new NullableTypeResolver(),
            new Shapes(scenario == "whole shape" ? null : Nullable,
                declaredSize: scenario == "declared size"));

        Assert.Same(body, expander.Rewrite(body, _ => scenario != "not chosen", out var expanded));
        Assert.Empty(expanded);
    }

    [Fact]
    public void ItNeedsItsCollaboratorsAndABody()
    {
        Assert.Throws<ArgumentNullException>(() => new NullableUnboxExpander(null!, new Shapes(Nullable)));
        Assert.Throws<ArgumentNullException>(() => new NullableUnboxExpander(new NullableTypeResolver(), null!));
        Assert.Throws<ArgumentNullException>(() => Expander().Rewrite(null!, static _ => true, out _));
        Assert.Throws<ArgumentNullException>(() => Expander().Rewrite(TwoUnboxes(), null!, out _));
    }

    private static NullableUnboxExpander Expander() => new(new NullableTypeResolver(), new Shapes(Nullable));

    private static CilMethodBody TwoUnboxes() =>
        Body(code => code.Local(CilOperation.LoadArgument, 0).Op(CilOperation.UnboxAny, new CilOperand.TypeIdentity(Nullable))
            .Local(CilOperation.StoreLocal, 0).Local(CilOperation.LoadArgument, 0).Op(CilOperation.UnboxAny, new CilOperand.TypeIdentity(Nullable))
            .Local(CilOperation.StoreLocal, 0).Op(CilOperation.LoadInt32, 0).Return());

    // The local each initobj clears, in order.
    private static IEnumerable<int> InitializedLocals(CilMethodBody body) => body.Instructions
        .Where(static instruction => instruction.Operation == CilOperation.InitializeObject)
        .Select(instruction => ((CilOperand.Index)body.Instructions[instruction.Offset - 1].Operand).Value);

    private static FieldInstanceModel Field(int token, string name, CliValueKind kind, CliTypeIdentity type) =>
        new(new FieldDefinitionModel(new(Assembly, token), new(Assembly, 0x02000001), name, kind, IsStatic: false),
            Nullable, type);

    // static int Run(object o), with a Nullable<int> local.
    private static CilMethodBody Body(Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(Int32, Object), 1);
        return new(method, 2, [CliValueKind.ValueType], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [Nullable],
        };
    }

    // The split rule, splitting only the one type.
    private sealed class Shapes(CliTypeIdentity? splits, bool declaredSize = false, CliTypeIdentity? value = null) : IStructSplitShapes
    {
        public StructSplitShape? Shape(CliTypeIdentity type) =>
            type.Equals(splits) ? new([new(HasValue), new(value is null ? Value : Value with { FieldType = value })], declaredSize, 2) : null;
    }
}
