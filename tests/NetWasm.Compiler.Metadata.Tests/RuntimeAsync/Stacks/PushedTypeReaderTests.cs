// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Stacks;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Stacks;

public sealed class PushedTypeReaderTests
{
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private static readonly CliTypeIdentity Point = Struct("Point");

    private static CliTypeIdentity? Read(CilOperation operation, CilOperand? operand = null, CliTypeIdentity? popped = null) =>
        new PushedTypeReader(new Fields()).Read(Method("Run", parameters: [Integer, Point]), Body() with { LocalSignatureTypes = [Point] },
            new(0, 1, operation, operand ?? new CilOperand.None()), [popped]);

    [Theory]
    [InlineData(CilOperation.SizeOf, CliValueKind.I4)]
    [InlineData(CilOperation.ConvertInt32Unsigned, CliValueKind.I4)]
    [InlineData(CilOperation.ConvertInt64Unsigned, CliValueKind.I8)]
    [InlineData(CilOperation.ConvertFloat32, CliValueKind.F4)]
    [InlineData(CilOperation.ConvertFloatUnsigned, CliValueKind.F8)]
    [InlineData(CilOperation.LoadArrayLength, CliValueKind.NativeInt)]
    [InlineData(CilOperation.LoadString, CliValueKind.ManagedReference)]
    [InlineData(CilOperation.LoadArrayElementReference, CliValueKind.ManagedReference)]
    public void AnOperationWithOneStackTypeGivesIt(CilOperation operation, CliValueKind kind) =>
        Assert.Equal(CliTypeIdentity.FromStackKind(kind), Read(operation));

    // Arithmetic gives a primitive's stack type, and nothing for an enum, a reference or an unknown operand.
    [Fact]
    public void ArithmeticKeepsAPrimitivesStackType()
    {
        Assert.Equal(CliTypeIdentity.FromStackKind(CliValueKind.F8), Read(CilOperation.Multiply, popped: CliTypeIdentity.Primitive("f8", CliValueKind.F8)));
        Assert.Equal(Integer, Read(CilOperation.Negate, popped: CliTypeIdentity.Primitive("u1", CliValueKind.I4)));
        Assert.Null(Read(CilOperation.Add, popped: CliTypeIdentity.Named(Assembly, "", "Color", true, CliValueKind.I4)));
        Assert.Null(Read(CilOperation.Add, popped: Object));
        Assert.Null(Read(CilOperation.Add));
    }

    [Fact]
    public void AnOperandGivesItsType()
    {
        var type = new CilOperand.TypeIdentity(Point);

        Assert.Equal(Point, Read(CilOperation.LoadArgument, new CilOperand.Index(1)));
        Assert.Equal(CliTypeIdentity.ManagedByReference(Point), Read(CilOperation.LoadLocalAddress, new CilOperand.Index(0)));
        Assert.Equal(CliTypeIdentity.ManagedByReference(Point), Read(CilOperation.LoadArrayElementAddress, type));
        Assert.Equal(Object, Read(CilOperation.IsInstance, type));
        Assert.Equal(Class("Item"), Read(CilOperation.IsInstance, new CilOperand.TypeIdentity(Class("Item"))));
        Assert.Equal(CliTypeIdentity.ManagedByReference(Point), Read(CilOperation.LoadStaticFieldAddress, new CilOperand.FieldInstance(Field("Made", Point))));
        Assert.Equal(Integer, Read(CilOperation.LoadStaticField, new CilOperand.Entity(Key(0x04000001))));
        Assert.Equal(CliTypeIdentity.ManagedByReference(Integer), Read(CilOperation.LoadStaticFieldAddress, new CilOperand.Entity(Key(0x04000001))));
        Assert.Null(Read(CilOperation.LoadTypeToken, type));
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var reader = new PushedTypeReader(new Fields());
        var instruction = new CilInstruction(0, 1, CilOperation.LoadNull, new CilOperand.None());
        Assert.Throws<ArgumentNullException>("method", () => reader.Read(null!, Body(), instruction, []));
        Assert.Throws<ArgumentNullException>("body", () => reader.Read(Method("Run"), null!, instruction, []));
        Assert.Throws<ArgumentNullException>("instruction", () => reader.Read(Method("Run"), Body(), null!, []));
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => new(key, Key(0x02000001), "Made", CliValueKind.I4, false);
    }
}
