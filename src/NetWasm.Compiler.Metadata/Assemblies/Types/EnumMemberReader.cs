// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Types;

internal sealed class EnumMemberReader : IEnumMemberReader
{
    public ImmutableArray<EnumMemberModel> Read(ImmutableArray<FieldDefinitionModel> fields, CliTypeIdentity underlyingType)
    {
        ArgumentNullException.ThrowIfNull(underlyingType);
        return
        [
            .. fields
                .Where(field => field.Name != "value__" && field.IsStatic)
                .OrderBy(field => field.Key.MetadataToken)
                .Select(field => new EnumMemberModel(field.Name, Cut(
                    field.LiteralValue ?? throw new BadImageFormatException($"enum member '{field.Name}' has no metadata constant"),
                    underlyingType))),
        ];
    }

    private static ulong Cut(ulong raw, CliTypeIdentity underlyingType) => underlyingType.CanonicalName switch
    {
        "primitive:i1" or "primitive:u1" => raw & byte.MaxValue,
        "primitive:i2" or "primitive:u2" => raw & ushort.MaxValue,
        "primitive:i4" or "primitive:u4" => raw & uint.MaxValue,
        "primitive:i8" or "primitive:u8" => raw,
        "primitive:char" => raw & ushort.MaxValue,
        _ => throw new BadImageFormatException($"enum has unsupported underlying type '{underlyingType.CanonicalName}'"),
    };
}
