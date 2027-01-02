// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

// How a primitive is stored and loaded: i4, i8, f4, f8, native, or the narrow u1, i1, u2 and i2, which a load widens
// by zero or sign extension. Types of one width and one extension share storage (u4 is i4, bool is u1, char is u2).
// An enum is stored as its underlying type; any other type has no primitive storage.
public static class PrimitiveStorageWidths
{
    public static string? Of(CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return (type is { Shape: CliTypeShape.Named, StackStorageType: { } storage } ? storage : type) is not
        {
            Shape: CliTypeShape.Primitive,
        } primitive
            ? null
            : primitive.CanonicalName switch
            {
                "primitive:i4" or "primitive:u4" => "i4",
                "primitive:i8" or "primitive:u8" => "i8",
                "primitive:f4" => "f4",
                "primitive:f8" => "f8",
                "primitive:nativeint" or "primitive:nativeuint" => "native",
                "primitive:u1" or "primitive:bool" => "u1",
                "primitive:i1" => "i1",
                "primitive:u2" or "primitive:char" => "u2",
                "primitive:i2" => "i2",
                _ => null,
            };
    }

    // What a store of the type writes, whatever the sign of its value: CIL has no stind.u1 or stind.u2, so a store through
    // a byte's, bool's or char's address names i1 or i2.
    public static string? StoredBytesOf(CliTypeIdentity type) => Of(type) switch
    {
        "u1" or "i1" => "1",
        "u2" or "i2" => "2",
        var width => width,
    };
}
