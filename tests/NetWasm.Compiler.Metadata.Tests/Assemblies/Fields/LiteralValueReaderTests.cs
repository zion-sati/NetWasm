// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Assemblies.Fields;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Fields;

public sealed class LiteralValueReaderTests
{
    private static readonly EntityKey Field = new(new AssemblyIdentity("A"), 0x04000001);

    public static TheoryData<object, ulong?> Literals => new()
    {
        { true, 1 }, { byte.MaxValue, 0xFF }, { (sbyte)-1, 0xFF }, { 'x', 'x' }, { ushort.MaxValue, 0xFFFF }, { (short)-1, 0xFFFF },
        { -1, 0xFFFFFFFF }, { uint.MaxValue, 0xFFFFFFFF }, { -1L, ulong.MaxValue }, { ulong.MaxValue, ulong.MaxValue }, { 1.5, null },
        { "text", null },
    };

    [Theory]
    [MemberData(nameof(Literals))]
    public void AnIntegersBitsAreRead(object literal, ulong? value) => Assert.Equal(value, Read(literal, null));

    [Theory]
    [InlineData(3, "has a truncated metadata constant")]
    [InlineData(5, "has trailing literal bytes")]
    public void AConstantHasItsTypesLength(byte length, string message) =>
        Assert.Equal($"field '{Field}' {message}", Assert.Throws<BadImageFormatException>(() => Read(1, length)).Message);

    [Fact]
    public void AReaderIsRequired() =>
        Assert.Throws<ArgumentNullException>("reader", () => new LiteralValueReader().Read(null!, default, Field));

    // Its blob's length changed to the one given.
    private static ulong? Read(object literal, byte? length)
    {
        var builder = new MetadataBuilder();
        builder.AddModule(0, builder.GetOrAddString("A.dll"), builder.GetOrAddGuid(Guid.NewGuid()), default, default);
        builder.AddConstant(builder.AddFieldDefinition(FieldAttributes.Literal, builder.GetOrAddString("F"), default), literal);
        builder.GetOrAddBlob(new byte[] { 7, 7, 7, 7, 7, 7 });
        var content = new BlobBuilder();
        new MetadataRootBuilder(builder).Serialize(content, 0, 0);
        var image = content.ToArray();
        if (length is { } changed)
        {
            using var original = MetadataReaderProvider.FromMetadataImage(ImmutableArray.Create(image));
            var metadata = original.GetMetadataReader();
            image[metadata.GetHeapMetadataOffset(HeapIndex.Blob) +
                MetadataTokens.GetHeapOffset(metadata.GetConstant(MetadataTokens.ConstantHandle(1)).Value)] = changed;
        }
        using var provider = MetadataReaderProvider.FromMetadataImage(ImmutableArray.Create(image));
        var reader = provider.GetMetadataReader();
        return new LiteralValueReader().Read(reader, reader.GetConstant(MetadataTokens.ConstantHandle(1)), Field);
    }
}
