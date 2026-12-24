// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;

namespace NetWasm.Compiler.Metadata.Assemblies.Fields;

internal sealed class FieldMarshallingReader : IFieldMarshallingReader
{
    public FieldMarshalling Read(MetadataReader reader, FieldDefinition field)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var descriptor = field.GetMarshallingDescriptor();
        if (descriptor.IsNil) return default;
        var blob = reader.GetBlobReader(descriptor);
        if (blob.Length == 1) return new((UnmanagedType)blob.ReadByte(), IsComplex: false, null, null);
        // The native type, the compressed size, then the optional element type.
        var native = (UnmanagedType)blob.ReadByte();
        if (native is not (UnmanagedType.ByValTStr or UnmanagedType.ByValArray) || !blob.TryReadCompressedInteger(out var size))
            return new(null, IsComplex: true, null, null);
        return new(native, IsComplex: true, size,
            native == UnmanagedType.ByValArray && blob.RemainingBytes > 0 ? (UnmanagedType)blob.ReadByte() : null);
    }
}
