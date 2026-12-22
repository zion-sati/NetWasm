// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers.Binary;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

public sealed class DescriptorOwnerWriterTests
{
    private readonly ManagedStaticDataBuildState _state = new();

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 1)]
    public void AMemberOfAGenericTypeNeedsItsTypeGiven(int arity, int expected)
    {
        var bytes = Write(4, 8, arity);

        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4)));
        Assert.Equal(expected, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8)));
        Assert.Equal(4, _state.MemberDescriptorDeclaringTypeIdOffset);
        Assert.Equal(8, _state.MemberDescriptorRequiresDeclaringTypeOffset);
    }

    [Fact]
    public void DescriptorTypesMayPlaceTheFieldsAlike()
    {
        Write(4, 8, 0);

        Assert.Equal(1, BinaryPrimitives.ReadInt32LittleEndian(Write(4, 8, 0).AsSpan(4)));
    }

    [Theory]
    [InlineData(12, 8, "DeclaringTypeId")]
    [InlineData(4, 12, "RequiresDeclaringType")]
    public void DescriptorTypesThatPlaceAFieldApartFail(int declaringType, int requiresDeclaringType, string field)
    {
        Write(4, 8, 0);

        Assert.Equal(
            $"member descriptor '{field}' fields do not share one layout",
            DescriptorShapes.Fails(() => Write(declaringType, requiresDeclaringType, 0)));
    }

    [Fact]
    public void ADescriptorIsRequired() =>
        Assert.Throws<ArgumentNullException>(() =>
            Writer(4, 8, 0).Write(null!, DescriptorShapes.DescriptorType, DescriptorShapes.Owner));

    private byte[] Write(int declaringType, int requiresDeclaringType, int arity)
    {
        var bytes = new byte[16];
        Writer(declaringType, requiresDeclaringType, arity).Write(bytes, DescriptorShapes.DescriptorType, DescriptorShapes.Owner);
        return bytes;
    }

    private DescriptorOwnerWriter Writer(int declaringType, int requiresDeclaringType, int arity) => new(
        new DescriptorShapes.Offsets(("DeclaringTypeId", declaringType), ("RequiresDeclaringType", requiresDeclaringType)),
        new DescriptorShapes.TypeIds(),
        new Definitions(arity),
        _state);

    private sealed class Definitions(int arity) : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            DescriptorShapes.DescriptorType with { GenericArity = arity };
    }
}
