// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Buffers;
using System.Collections.Immutable;
using System.IO;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// A compiled body's numbers as a segment holds them, in LEB128: the places, each by its distance from the one before; then
/// where the segment holds each order (UnitOrderCodec). No bytes when there are none.
/// </summary>
internal static class UnitCodeNumbersCodec
{
    private const byte HasFrom = 1;
    private const byte HasLower = 2;
    // A place's offset, length and lower bound, its flags, and its number and the one it is counted from.
    private const int MaximumPlaceLength = 3 * UnitLeb128.MaximumLength + 1 + 2 * (1 + 2 * UnitLeb128.MaximumLength);
    private const int MaximumOrderLength = 2 * UnitLeb128.MaximumLength;

    // The most bytes they can take, without the orders themselves.
    internal static long MaximumLength(UnitCodeNumbers numbers)
    {
        ArgumentNullException.ThrowIfNull(numbers);
        return 2 * UnitLeb128.MaximumLength + (long)numbers.Places.Length * MaximumPlaceLength + (long)numbers.Orders.Length * MaximumOrderLength;
    }

    internal static byte[] Write(UnitCodeNumbers numbers, Func<ImmutableArray<ProgramNumber>, long> orderPlace)
    {
        ArgumentNullException.ThrowIfNull(numbers);
        ArgumentNullException.ThrowIfNull(orderPlace);
        if (numbers.IsEmpty) return [];
        var bytes = new ArrayBufferWriter<byte>();
        Unsigned(bytes, (uint)numbers.Places.Length);
        var end = 0;
        foreach (var place in numbers.Places)
        {
            Unsigned(bytes, checked((uint)(place.Offset - end)));
            Unsigned(bytes, (uint)place.Length);
            end = place.Offset + place.Length;
            Byte(bytes, (byte)((place.Constant.From is null ? 0 : HasFrom) | (place.Constant.Lower is null ? 0 : HasLower)));
            Number(bytes, place.Constant.Number);
            if (place.Constant.From is { } from) Number(bytes, from);
            if (place.Constant.Lower is { } lower) Unsigned(bytes, lower);
        }
        Unsigned(bytes, (uint)numbers.Orders.Length);
        foreach (var order in numbers.Orders)
        {
            var (offset, length) = UnitStoreFormat.Unpack(orderPlace(order));
            Unsigned(bytes, (uint)offset);
            Unsigned(bytes, (uint)length);
        }
        return bytes.WrittenSpan.ToArray();
    }

    internal static UnitCodeNumbers Read(ReadOnlySpan<byte> bytes, Func<long, ImmutableArray<ProgramNumber>> order)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (bytes.IsEmpty) return UnitCodeNumbers.None;
        var reader = new WasmBodyReader(bytes);
        var places = ImmutableArray.CreateBuilder<UnitNumberPlace>();
        var end = 0;
        for (var left = reader.Unsigned(); left != 0; left--)
        {
            var offset = Integer((long)end + reader.Unsigned());
            var length = Integer(reader.Unsigned());
            end = Integer((long)offset + length);
            var flags = reader.Byte();
            var constant = new NumberConstant(Number(ref reader)) { From = (flags & HasFrom) != 0 ? Number(ref reader) : null };
            places.Add(new(offset, length, (flags & HasLower) != 0 ? constant with { Lower = reader.Unsigned() } : constant));
        }
        var orders = ImmutableArray.CreateBuilder<ImmutableArray<ProgramNumber>>();
        for (var left = reader.Unsigned(); left != 0; left--)
        {
            var offset = Integer(reader.Unsigned());
            orders.Add(order(UnitStoreFormat.Pack(offset, Integer(reader.Unsigned()))));
        }
        return reader.Position == bytes.Length
            ? new(places.ToImmutable(), orders.ToImmutable())
            : throw new InvalidDataException("A unit's numbers are longer than they read.");
    }

    private static void Number(ArrayBufferWriter<byte> bytes, ProgramNumber number)
    {
        Byte(bytes, (byte)number.Kind);
        Signed(bytes, number.Value);
        Signed(bytes, number.Offset);
    }

    private static ProgramNumber Number(ref WasmBodyReader reader)
    {
        var kind = (ProgramNumberKind)reader.Byte();
        var value = Integer(reader.Signed());
        return new ProgramNumber(kind, value).Plus(Integer(reader.Signed()));
    }

    internal static int Integer(long value) => value is >= int.MinValue and <= int.MaxValue
        ? (int)value
        : throw new InvalidDataException("A unit's numbers are damaged: one is no 32-bit integer.");

    internal static void Byte(IBufferWriter<byte> bytes, byte value)
    {
        bytes.GetSpan(1)[0] = value;
        bytes.Advance(1);
    }

    internal static void Unsigned(IBufferWriter<byte> bytes, uint value) =>
        bytes.Advance(UnitLeb128.WriteUnsigned(value, bytes.GetSpan(UnitLeb128.MaximumLength)));

    internal static void Signed(IBufferWriter<byte> bytes, long value) =>
        bytes.Advance(UnitLeb128.WriteSigned(value, bytes.GetSpan(UnitLeb128.MaximumLength)));
}
