// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// A primitive's native size, which is also its C alignment; 0 for a type that is not one.
internal static class NativePrimitiveSizes
{
    public static int Of(CliTypeIdentity type, int pointerSize) => type.CanonicalName switch
    {
        "primitive:i1" or "primitive:u1" or "primitive:bool" => 1,
        "primitive:i2" or "primitive:u2" or "primitive:char" => 2,
        "primitive:i4" or "primitive:u4" or "primitive:f4" => 4,
        "primitive:i8" or "primitive:u8" or "primitive:f8" => 8,
        "primitive:nativeint" or "primitive:nativeuint" => pointerSize,
        _ => 0,
    };
}
