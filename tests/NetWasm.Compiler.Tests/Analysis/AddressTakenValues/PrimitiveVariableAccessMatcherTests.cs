// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// Which accesses through a primitive's or enum's address load or store its whole value, and the zero its initobj stores.
public sealed class PrimitiveVariableAccessMatcherTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity UInt32 = CliTypeIdentity.Primitive("u4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly CliTypeIdentity SByte = CliTypeIdentity.Primitive("i1", CliValueKind.I4);
    private static readonly CliTypeIdentity Native = CliTypeIdentity.Primitive("nativeint", CliValueKind.NativeInt);
    private static readonly CliTypeIdentity Point = CliTypeIdentity.Named(Assembly, "Fixture", "Point", isValueType: true);
    private static readonly PrimitiveVariableAccessMatcher Matcher = new();

    [Fact]
    public void ItTakesThePrimitiveKinds() =>
        Assert.Equal(
            [CliValueKind.I4, CliValueKind.I8, CliValueKind.F4, CliValueKind.F8, CliValueKind.NativeInt], Matcher.Kinds);

    // A type of the variable's width and signedness, u4 for an i4 too, loads and stores its value.
    [Theory]
    [InlineData(CilOperation.LoadObject)]
    [InlineData(CilOperation.StoreObject)]
    public void AnAccessOfTheVariablesWidthIsItsValue(CilOperation operation)
    {
        Assert.Same(WholeVariableAccess.Value, Matcher.Match(Typed(operation, Int32), Int32));
        Assert.Same(WholeVariableAccess.Value, Matcher.Match(Typed(operation, UInt32), Int32));
        Assert.Same(WholeVariableAccess.Value, Matcher.Match(Typed(operation, Native), Native));
    }

    // A store writes its bytes whatever their signedness; a load of the other signedness reads another value; an access
    // of another width or of no primitive does not fold.
    [Fact]
    public void OnlyAStoreMayNameTheOtherSignedness()
    {
        Assert.Same(WholeVariableAccess.Value, Matcher.Match(Typed(CilOperation.StoreObject, SByte), Byte));
        Assert.Same(WholeVariableAccess.Value, Matcher.Match(Typed(CilOperation.StoreObject, CliTypeIdentity.Primitive("i2", CliValueKind.I4)), CliTypeIdentity.Primitive("char", CliValueKind.I4)));
        Assert.Null(Matcher.Match(Typed(CilOperation.LoadObject, SByte), Byte));
        Assert.Null(Matcher.Match(Typed(CilOperation.StoreObject, Int64), Int32));
        Assert.Null(Matcher.Match(Typed(CilOperation.StoreObject, Point), Int32));
        Assert.Null(Matcher.Match(Typed(CilOperation.LoadObject, Point), Int32));
    }

    // The variable's own value field, as an instantiated field of its own type, is its value; another type's is not.
    [Fact]
    public void ItsOwnValueFieldIsItsValue()
    {
        Assert.Same(WholeVariableAccess.Value, Matcher.Match(Field(CilOperation.LoadField, Int32, Int32), Int32));
        Assert.Same(WholeVariableAccess.Value, Matcher.Match(Field(CilOperation.StoreField, Byte, SByte), Byte));
        Assert.Null(Matcher.Match(Field(CilOperation.LoadField, Point, Int32), Int32));
        Assert.Null(Matcher.Match(Field(CilOperation.LoadField, Int32, Int64), Int32));
        Assert.Null(Matcher.Match(new CilInstruction(0, 1, CilOperation.LoadField, new CilOperand.Entity(new EntityKey(Assembly, 0x04000001))), Int32));
    }

    public static TheoryData<CliTypeIdentity, CilOperation, CilOperand> Zeros() => new()
    {
        { Int32, CilOperation.LoadInt32, new CilOperand.ConstantI4(0) },
        { Byte, CilOperation.LoadInt32, new CilOperand.ConstantI4(0) },
        { SByte, CilOperation.LoadInt32, new CilOperand.ConstantI4(0) },
        { CliTypeIdentity.Primitive("u2", CliValueKind.I4), CilOperation.LoadInt32, new CilOperand.ConstantI4(0) },
        { CliTypeIdentity.Primitive("i2", CliValueKind.I4), CilOperation.LoadInt32, new CilOperand.ConstantI4(0) },
        { Int64, CilOperation.LoadInt64, new CilOperand.ConstantI8(0) },
        { CliTypeIdentity.Primitive("f4", CliValueKind.F4), CilOperation.LoadFloat32, new CilOperand.ConstantF4(0) },
        { CliTypeIdentity.Primitive("f8", CliValueKind.F8), CilOperation.LoadFloat64, new CilOperand.ConstantF8(0) },
        {
            CliTypeIdentity.Named(Assembly, "Fixture", "State", isValueType: true).WithStackStorageType(Byte),
            CilOperation.LoadInt32, new CilOperand.ConstantI4(0)
        },
    };

    [Theory]
    [MemberData(nameof(Zeros))]
    public void AnInitobjStoresTheVariablesZero(CliTypeIdentity type, CilOperation zero, CilOperand operand) =>
        Assert.Equal((zero, operand), Matcher.Match(Typed(CilOperation.InitializeObject, type), type)!.Zero);

    // A native integer's zero depends on the target, so its initobj stays a store through its address.
    [Fact]
    public void ANativeIntegersInitobjDoesNotFold() =>
        Assert.Null(Matcher.Match(Typed(CilOperation.InitializeObject, Native), Native));

    // A variable of no primitive storage, an enum whose identity lacks its underlying type for one, has no accesses.
    [Fact]
    public void AVariableOfNoPrimitiveStorageHasNone() =>
        Assert.Null(Matcher.Match(Typed(CilOperation.LoadObject, Int32),
            CliTypeIdentity.Named(Assembly, "Fixture", "State", isValueType: true)));

    [Fact]
    public void MissingArgumentsThrow()
    {
        Assert.Throws<ArgumentNullException>(() => Matcher.Match(null!, Int32));
        Assert.Throws<ArgumentNullException>(() => Matcher.Match(Typed(CilOperation.LoadObject, Int32), null!));
    }

    private static CilInstruction Typed(CilOperation operation, CliTypeIdentity type) =>
        new(0, 1, operation, new CilOperand.TypeIdentity(type));

    private static CilInstruction Field(CilOperation operation, CliTypeIdentity owner, CliTypeIdentity type) =>
        new(0, 1, operation, new CilOperand.FieldInstance(new FieldInstanceModel(
            new FieldDefinitionModel(new(Assembly, 0x04000001), new(Assembly, 0x02000001), "m_value", type.StackKind, false)
            {
                SignatureType = type,
            },
            owner, type)));
}
