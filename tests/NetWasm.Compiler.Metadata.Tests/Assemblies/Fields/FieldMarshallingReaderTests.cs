// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection;
using System.Runtime.InteropServices;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Metadata.Assemblies.Fields;
using NetWasm.Compiler.Metadata.Tests.TypeNames;

namespace NetWasm.Compiler.Metadata.Tests.Assemblies.Fields;

public sealed class FieldMarshallingReaderTests
{
    // The native type alone; an inline string or array with its size and element type; anything more, or a size that does
    // not read, is complex.
    [Theory]
    [InlineData(null, null, false, null, null)]
    [InlineData(new byte[] { (byte)UnmanagedType.U1 }, UnmanagedType.U1, false, null, null)]
    [InlineData(new byte[] { (byte)UnmanagedType.ByValTStr, 16 }, UnmanagedType.ByValTStr, true, 16, null)]
    [InlineData(new byte[] { (byte)UnmanagedType.ByValArray, 4, (byte)UnmanagedType.U1 }, UnmanagedType.ByValArray, true, 4, UnmanagedType.U1)]
    [InlineData(new byte[] { (byte)UnmanagedType.ByValArray, 3 }, UnmanagedType.ByValArray, true, 3, null)]
    [InlineData(new byte[] { (byte)UnmanagedType.ByValTStr, 0xFF }, null, true, null, null)]
    [InlineData(new byte[] { (byte)UnmanagedType.SafeArray, 3 }, null, true, null, null)]
    public void AFieldsDescriptorIsItsMarshalling(byte[]? descriptor, UnmanagedType? native, bool complex, int? size, UnmanagedType? element)
    {
        using var metadata = TypeNameFixture.Read(builder =>
        {
            var field = builder.AddFieldDefinition(FieldAttributes.Public, builder.GetOrAddString("F"), default);
            if (descriptor is not null) builder.AddMarshallingDescriptor(field, builder.GetOrAddBlob(descriptor));
        });
        var reader = metadata.GetMetadataReader();

        Assert.Equal(new FieldMarshalling(native, complex, size, element),
            new FieldMarshallingReader().Read(reader, reader.GetFieldDefinition(MetadataTokens.FieldDefinitionHandle(1))));
    }

    [Fact]
    public void AReaderIsRequired() =>
        Assert.Throws<ArgumentNullException>("reader", () => new FieldMarshallingReader().Read(null!, default));
}
