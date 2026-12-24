// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// The top-level annotation: its NullableAttribute, else the nearest NullableContextAttribute on the method or an enclosing
// type.
internal sealed class NonNullableReader : INonNullableReader
{
    private const string NullableAttribute = "System.Runtime.CompilerServices.NullableAttribute";
    private const string ContextAttribute = "System.Runtime.CompilerServices.NullableContextAttribute";
    private const byte NotNull = 1;

    private readonly IAttributeFinder _attributes;

    public NonNullableReader(IAttributeFinder attributes)
    {
        _attributes = attributes ?? throw new ArgumentNullException(nameof(attributes));
    }

    public (ImmutableArray<bool> Parameters, bool Result) Read(MetadataReader reader, MethodDefinition method, int count)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var context = FirstByte(reader, method.GetCustomAttributes(), ContextAttribute) ?? TypeContext(reader, method.GetDeclaringType());
        var annotations = new byte?[count + 1];
        foreach (var handle in method.GetParameters())
        {
            var parameter = reader.GetParameter(handle);
            if (parameter.SequenceNumber <= count)
                annotations[parameter.SequenceNumber] = FirstByte(reader, parameter.GetCustomAttributes(), NullableAttribute);
        }
        bool IsNotNull(int index) => (annotations[index] ?? context) == NotNull;
        return ([.. Enumerable.Range(1, count).Select(IsNotNull)], IsNotNull(0));
    }

    private byte? TypeContext(MetadataReader reader, TypeDefinitionHandle handle)
    {
        while (!handle.IsNil)
        {
            var type = reader.GetTypeDefinition(handle);
            if (FirstByte(reader, type.GetCustomAttributes(), ContextAttribute) is { } value) return value;
            handle = type.GetDeclaringType();
        }
        return null;
    }

    // NullableContextAttribute takes one byte. NullableAttribute takes one byte or a byte array whose first element
    // describes the outermost type.
    private byte? FirstByte(MetadataReader reader, CustomAttributeHandleCollection attributes, string name)
    {
        if (_attributes.Find(reader, attributes, name) is not { } attribute) return null;
        var value = reader.GetBlobReader(attribute.Value);
        if (value.Length < 5 || value.ReadUInt16() != 1) return null;
        if (value.Length == 5) return value.ReadByte();
        return value.ReadInt32() > 0 ? value.ReadByte() : null;
    }
}
