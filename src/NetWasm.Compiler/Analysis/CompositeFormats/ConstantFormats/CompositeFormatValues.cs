// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;

// The types a rewritten format call passes its arguments as, compared by reference.
internal static class CompositeFormatValues
{
    public static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    public static readonly CliTypeIdentity String =
        CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    // The integers HexHole writes, as InterpolatedHexHoleRewriter's helper does.
    public static readonly FrozenSet<string> PrimitiveIntegers = new[]
    {
        "primitive:u1", "primitive:i1", "primitive:i2", "primitive:u2", "primitive:i4", "primitive:u4",
        "primitive:i8", "primitive:u8", "primitive:nativeint", "primitive:nativeuint",
    }.ToFrozenSet(StringComparer.Ordinal);
}
