// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// An integer type of fewer than 32 bits, held on the stack as an int32 that can hold more: bool, char, an 8- or
// 16-bit integer, or an enum of one. Its values, and the conversion that truncates an int32 or a native int to them.
internal sealed record NarrowIntegerType(IntegerRange Range, CilOperand.NumericConversion Conversion)
{
    private static readonly NarrowIntegerType Unsigned8 = new(new(0, byte.MaxValue), new(8, true, false, false, false));
    private static readonly NarrowIntegerType Signed8 = new(new(sbyte.MinValue, sbyte.MaxValue), new(8, false, false, false, false));
    private static readonly NarrowIntegerType Unsigned16 = new(new(0, ushort.MaxValue), new(16, true, false, false, false));
    private static readonly NarrowIntegerType Signed16 = new(new(short.MinValue, short.MaxValue), new(16, false, false, false, false));

    // The type, or an enum's underlying type, when it is narrow.
    internal static NarrowIntegerType? Of(CliTypeIdentity type, ITypeDefinitionResolver types) =>
        (StackStorageTypes.Of(type, types) ?? type).CanonicalName switch
        {
            "primitive:u1" or "primitive:bool" => Unsigned8,
            "primitive:i1" => Signed8,
            "primitive:u2" or "primitive:char" => Unsigned16,
            "primitive:i2" => Signed16,
            _ => null,
        };

    // The values a conversion to 8 or 16 bits leaves, checked or not.
    internal static NarrowIntegerType? Of(CilOperand.NumericConversion conversion) =>
        (conversion.BitWidth, conversion.DestinationUnsigned, conversion.Native) switch
        {
            (8, true, false) => Unsigned8,
            (8, false, false) => Signed8,
            (16, true, false) => Unsigned16,
            (16, false, false) => Signed16,
            _ => null,
        };
}
