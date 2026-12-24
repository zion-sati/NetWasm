// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Arrays whose elements reduce to the same type convert to each other (an enum through its underlying type); a value
// type with none converts only to itself. The enum's underlying type comes from its definition where the identity lacks
// it (StackStorageTypes): read from the identity, Avalonia's WindowState[] lost its casts to the other int enum arrays
// in some builds.
internal sealed class ReducedArrayElementResolver(ITypeDefinitionResolver typeDefinitions) : IReducedArrayElementResolver
{
    private readonly ITypeDefinitionResolver _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));

    public string? Resolve(CliTypeIdentity type)
    {
        var storage = StackStorageTypes.Of(type, _typeDefinitions) ?? type;
        return storage.CanonicalName switch
        {
            "primitive:i1" or "primitive:u1" => "i1/u1",
            "primitive:i2" or "primitive:u2" => "i2/u2",
            "primitive:i4" or "primitive:u4" => "i4/u4",
            "primitive:i8" or "primitive:u8" => "i8/u8",
            "primitive:nativeint" or "primitive:nativeuint" => "nativeint/nativeuint",
            _ => null,
        };
    }
}
