// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Fields;

internal sealed class FieldInitialDataReader : IFieldInitialDataReader
{
    private static readonly Dictionary<string, int> PrimitiveSizes = new(StringComparer.Ordinal)
    {
        ["primitive:boolean"] = 1,
        ["primitive:i1"] = 1,
        ["primitive:u1"] = 1,
        ["primitive:char"] = 2,
        ["primitive:i2"] = 2,
        ["primitive:u2"] = 2,
        ["primitive:i4"] = 4,
        ["primitive:u4"] = 4,
        ["primitive:r4"] = 4,
        ["primitive:i8"] = 8,
        ["primitive:u8"] = 8,
        ["primitive:r8"] = 8,
    };

    public void Read(PEReader image, AssemblyDefinitions definitions)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(definitions);
        ILookup<string, TypeDefinitionModel>? typesByName = null;
        foreach (var (token, field) in definitions.Fields.ToArray())
        {
            var address = definitions.Reader.GetFieldDefinition((FieldDefinitionHandle)definitions.Tokens.Handle(token)).GetRelativeVirtualAddress();
            if (address == 0) continue;
            if (!PrimitiveSizes.TryGetValue(field.SignatureType.CanonicalName, out var size))
            {
                typesByName ??= definitions.Types.Values.ToLookup(type => type.FullName, StringComparer.Ordinal);
                size = typesByName[field.SignatureType.FullName!].Single().DeclaredSize;
            }
            definitions.Fields[token] = field with { InitialData = image.GetSectionData(address).GetContent(0, size) };
        }
    }
}
