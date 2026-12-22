// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// Which accesses through a vector's address load or store its whole value or read its lane, and the default its
// initobj stores.
public sealed class VectorVariableAccessMatcherTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Single = CliTypeIdentity.Primitive("f4", CliValueKind.F4);
    private static readonly CliTypeIdentity Vector = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(TestCoreLib.Assembly, "System.Runtime.Intrinsics", "Vector128`1", isValueType: true), [Int32]);
    private static readonly CliTypeIdentity Vector4 = CliTypeIdentity.Named(TestCoreLib.Assembly, "System.Numerics", "Vector4", isValueType: true);
    private static readonly CliTypeIdentity Vector2 = CliTypeIdentity.Named(TestCoreLib.Assembly, "System.Numerics", "Vector2", isValueType: true);
    private static readonly CilOperand LaneX = new CilOperand.Entity(new EntityKey(Assembly, 0x04000020));
    private static readonly VectorVariableAccessMatcher Matcher = new(new Lanes());

    [Fact]
    public void ItTakesVectors() => Assert.Equal([CliValueKind.V128], Matcher.Kinds);

    // Any vector type of the variable's width views its value; a narrower view, or a type of no vector, does not.
    [Theory]
    [InlineData(CilOperation.LoadObject)]
    [InlineData(CilOperation.StoreObject)]
    public void AViewAsWideAsTheVariableIsItsValue(CilOperation operation)
    {
        Assert.Same(WholeVariableAccess.Value, Matcher.Match(Typed(operation, Vector4), Vector4));
        Assert.Same(WholeVariableAccess.Value, Matcher.Match(Typed(operation, Vector), Vector4));
        Assert.Null(Matcher.Match(Typed(operation, Vector2), Vector4));
        Assert.Null(Matcher.Match(Typed(operation, Int32), Vector4));
    }

    [Fact]
    public void AnInitobjStoresTheVectorsDefault() =>
        Assert.Equal((CilOperation.DefaultValue, new CilOperand.TypeIdentity(Vector4)),
            Matcher.Match(Typed(CilOperation.InitializeObject, Vector4), Vector4)!.Zero);

    // A read of its own field, by instantiated field or by a System.Numerics vector's lane token, reads its lane; a
    // store to one, another type's field, and a token that names no lane do not fold.
    [Fact]
    public void OnlyAReadOfItsOwnFieldOrLaneFolds()
    {
        Assert.Same(WholeVariableAccess.Value, Matcher.Match(Field(CilOperation.LoadField, Vector4), Vector4));
        Assert.Same(WholeVariableAccess.Value, Matcher.Match(new CilInstruction(0, 1, CilOperation.LoadField, LaneX), Vector4));
        Assert.Null(Matcher.Match(Field(CilOperation.StoreField, Vector4), Vector4));
        Assert.Null(Matcher.Match(Field(CilOperation.LoadField, Vector2), Vector4));
        Assert.Null(Matcher.Match(new CilInstruction(0, 1, CilOperation.StoreField, LaneX), Vector4));
        Assert.Null(Matcher.Match(
            new CilInstruction(0, 1, CilOperation.LoadField, new CilOperand.Entity(new EntityKey(Assembly, 0x04000021))), Vector4));
    }

    [Fact]
    public void MissingArgumentsThrow()
    {
        Assert.Throws<ArgumentNullException>(() => new VectorVariableAccessMatcher(null!));
        Assert.Throws<ArgumentNullException>(() => Matcher.Match(null!, Vector4));
        Assert.Throws<ArgumentNullException>(() => Matcher.Match(Typed(CilOperation.LoadObject, Vector4), null!));
    }

    private static CilInstruction Typed(CilOperation operation, CliTypeIdentity type) =>
        new(0, 1, operation, new CilOperand.TypeIdentity(type));

    private static CilInstruction Field(CilOperation operation, CliTypeIdentity owner) =>
        new(0, 1, operation, new CilOperand.FieldInstance(new FieldInstanceModel(
            new FieldDefinitionModel(new(Assembly, 0x04000001), new(Assembly, 0x02000001), "X", CliValueKind.F4, false)
            {
                SignatureType = Single,
            },
            owner, Single)));

    // LaneX is lane 0 of any vector; every other operand is no lane.
    private sealed class Lanes : IVectorLaneFields
    {
        public int? Lane(CilOperand field, CliTypeIdentity vector) => field.Equals(LaneX) ? 0 : null;
    }
}
