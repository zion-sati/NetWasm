// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// A reference variable's initobj through its address stores null, and a load or store of its own type is its value;
// a load or store naming another type, and an initobj of a value type, do not fold.
public sealed class ReferenceVariableAccessMatcherTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(Assembly, "Fixture", "Shape", isValueType: false);
    private static readonly CliTypeIdentity Other = CliTypeIdentity.Named(Assembly, "Fixture", "Other", isValueType: false);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    [Fact]
    public void ItTakesReferences() =>
        Assert.Equal([CliValueKind.ManagedReference], new ReferenceVariableAccessMatcher().Kinds);

    // initobj of any reference type writes the same null, as an Unsafe.As view of the variable may name another.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnInitobjOfAReferenceTypeStoresNull(bool viewed)
    {
        var access = Access(CilOperation.InitializeObject, viewed ? Other : Shape);

        Assert.Equal((CilOperation.LoadNull, new CilOperand.None()), new ReferenceVariableAccessMatcher().Match(access, Shape)!.Zero);
    }

    [Theory]
    [InlineData(CilOperation.LoadObject)]
    [InlineData(CilOperation.StoreObject)]
    public void ALoadOrStoreOfItsOwnTypeIsItsValue(CilOperation operation)
    {
        Assert.Same(WholeVariableAccess.Value, new ReferenceVariableAccessMatcher().Match(Access(operation, Shape), Shape));
        Assert.Null(new ReferenceVariableAccessMatcher().Match(Access(operation, Other), Shape));
    }

    // ldind.ref and stind.ref, which C# writes for every ref or out parameter of a class, name no type but object.
    [Theory]
    [InlineData(CilOperation.LoadObject)]
    [InlineData(CilOperation.StoreObject)]
    public void AnAccessToAnyReferenceIsItsValue(CilOperation operation) =>
        Assert.Same(WholeVariableAccess.Value,
            new ReferenceVariableAccessMatcher().Match(Access(operation, CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false)), Shape));

    [Fact]
    public void OtherAccessesDoNotFold()
    {
        Assert.Null(new ReferenceVariableAccessMatcher().Match(
            new CilInstruction(0, 1, CilOperation.LoadField, new CilOperand.Entity(new EntityKey(Assembly, 0x04000001))), Shape));
        Assert.Null(new ReferenceVariableAccessMatcher().Match(
            new CilInstruction(0, 1, CilOperation.LoadObject, new CilOperand.None()), Shape));
    }

    [Fact]
    public void AnInitobjOfAValueTypeDoesNotFold() =>
        Assert.Null(new ReferenceVariableAccessMatcher().Match(Access(CilOperation.InitializeObject, Int32), Shape));

    [Fact]
    public void AnInitobjNamingNoTypeDoesNotFold() =>
        Assert.Null(new ReferenceVariableAccessMatcher().Match(
            new CilInstruction(0, 1, CilOperation.InitializeObject, new CilOperand.None()), Shape));

    [Fact]
    public void MissingArgumentsThrow()
    {
        Assert.Throws<ArgumentNullException>(() => new ReferenceVariableAccessMatcher().Match(null!, Shape));
        Assert.Throws<ArgumentNullException>(() =>
            new ReferenceVariableAccessMatcher().Match(Access(CilOperation.InitializeObject, Shape), null!));
    }

    private static CilInstruction Access(CilOperation operation, CliTypeIdentity type) =>
        new(0, 1, operation, new CilOperand.TypeIdentity(type));
}
