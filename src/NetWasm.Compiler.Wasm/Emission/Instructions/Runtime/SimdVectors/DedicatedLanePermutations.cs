// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;

// The i8x16.shuffle immediates that both engines lower to one dedicated instruction. On aarch64 Cranelift matches a
// shuffle's immediate against a broadcast of one lane of the first operand (dup), sixteen consecutive bytes of the two
// operands' concatenation (ext), the interleaves (zip1/2, uzp1/2, trn1/2 of 8-, 16-, 32- and 64-bit lanes) and the
// in-lane reversals (rev16, rev32, rev64); any other immediate becomes a two-register tbl, whose operands it first moves
// into a consecutive register pair and whose immediate it loads from the constant pool at each use. x64 lowers each of
// these to one shuffle instruction as well (pshufd, pshuflw/pshufhw, palignr, punpck, or pshufb with the immediate in
// memory). A permutation of one vector is a shuffle of it and itself, where lane i of the second operand is lane i of
// the first, or of it and zero, where every lane of the second is zero: an immediate that reads the same bytes from
// those operands is the same permutation, so a rotation written within the first operand is the ext of the vector and
// itself.
internal static class DedicatedLanePermutations
{
    // uzp, zip and trn of each lane width, then rev16/rev32/rev64 of bytes, 16-bit and 32-bit lanes, lowest lane
    // first: (lanes 0-7 as a little-endian long, lanes 8-15 likewise).
    private static readonly (ulong Low, ulong High)[] Interleaves =
    [
        (0x0e0c_0a08_0604_0200, 0x1e1c_1a18_1614_1210), (0x0f0d_0b09_0705_0301, 0x1f1d_1b19_1715_1311),
        (0x0d0c_0908_0504_0100, 0x1d1c_1918_1514_1110), (0x0f0e_0b0a_0706_0302, 0x1f1e_1b1a_1716_1312),
        (0x0b0a0908_03020100, 0x1b1a1918_13121110), (0x0f0e0d0c_07060504, 0x1f1e1d1c_17161514),
        (0x0706050403020100, 0x1716151413121110), (0x0f0e0d0c0b0a0908, 0x1f1e1d1c1b1a1918),
        (0x1303_1202_1101_1000, 0x1707_1606_1505_1404), (0x1b0b_1a0a_1909_1808, 0x1f0f_1e0e_1d0d_1c0c),
        (0x1312_0302_1110_0100, 0x1716_0706_1514_0504), (0x1b1a_0b0a_1918_0908, 0x1f1e_0f0e_1d1c_0d0c),
        (0x13121110_03020100, 0x17161514_07060504), (0x1b1a1918_0b0a0908, 0x1f1e1d1c_0f0e0d0c),
        (0x1606_1404_1202_1000, 0x1e0e_1c0c_1a0a_1808), (0x1707_1505_1303_1101, 0x1f0f_1d0d_1b0b_1909),
        (0x1514_0504_1110_0100, 0x1d1c_0d0c_1918_0908), (0x1716_0706_1312_0302, 0x1f1e_0f0e_1b1a_0b0a),
        (0x13121110_03020100, 0x1b1a1918_0b0a0908), (0x17161514_07060504, 0x1f1e1d1c_0f0e0d0c),
        (0x0607_0405_0203_0001, 0x0e0f_0c0d_0a0b_0809), (0x04050607_00010203, 0x0c0d0e0f_08090a0b),
        (0x05040706_01000302, 0x0d0c0f0e_09080b0a), (0x0001020304050607, 0x08090a0b0c0d0e0f),
        (0x0100030205040706, 0x09080b0a0d0c0f0e), (0x0302010007060504, 0x0b0a09080f0e0d0c),
    ];

    // The dedicated immediate that reads, from the vector and itself or, where secondIsZero, the vector and zero, the
    // bytes lanes read: lanes itself when it is dedicated, else the first equivalent one (broadcasts, concatenations,
    // then interleaves), or null where none is.
    internal static byte[]? Equivalent(ReadOnlySpan<byte> lanes, bool secondIsZero)
    {
        if (lanes.Length != 16) throw new ArgumentException("A shuffle immediate has 16 byte lanes.", nameof(lanes));
        if (Contains(lanes)) return lanes.ToArray();
        foreach (var candidate in Candidates.Value)
        {
            if (ReadsTheSame(candidate, lanes, secondIsZero)) return candidate;
        }
        return null;
    }

    internal static bool Contains(ReadOnlySpan<byte> lanes)
    {
        if (lanes.Length != 16) throw new ArgumentException("A shuffle immediate has 16 byte lanes.", nameof(lanes));
        return Broadcast(lanes) || Concatenation(lanes) || Interleave(lanes);
    }

    // Lane i of the second operand is lane i of the first (the vector and itself), or any byte of it is zero.
    private static bool ReadsTheSame(byte[] candidate, ReadOnlySpan<byte> lanes, bool secondIsZero)
    {
        for (var index = 0; index < 16; index++)
        {
            var same = secondIsZero
                ? lanes[index] >= 16 ? candidate[index] >= 16 : candidate[index] == lanes[index]
                : candidate[index] % 16 == lanes[index] % 16;
            if (!same) return false;
        }
        return true;
    }

    // Every dedicated immediate: each lane of each width broadcast, each concatenation, then the interleaves.
    private static readonly Lazy<byte[][]> Candidates = new(static () =>
    [
        .. new[] { 1, 2, 4, 8 }.SelectMany(static width => Enumerable.Range(0, 16 / width).Select(lane =>
            Enumerable.Range(0, 16).Select(index => (byte)(lane * width + index % width)).ToArray())),
        .. Enumerable.Range(0, 16).Select(static start => Enumerable.Range(start, 16).Select(static index => (byte)index).ToArray()),
        .. Interleaves.Select(static known => BitConverter.GetBytes(known.Low).Concat(BitConverter.GetBytes(known.High)).ToArray()),
    ]);

    // One lane of the first operand in every lane, for lanes of 1, 2, 4 or 8 bytes (dup).
    private static bool Broadcast(ReadOnlySpan<byte> lanes)
    {
        for (var width = 1; width <= 8; width *= 2)
        {
            var first = lanes[0];
            if (first % width != 0 || first + width > 16) continue;
            var matches = true;
            for (var index = 0; index < 16 && matches; index++) matches = lanes[index] == first + index % width;
            if (matches) return true;
        }
        return false;
    }

    // Sixteen consecutive bytes of the two operands' concatenation from byte n of the first (ext).
    private static bool Concatenation(ReadOnlySpan<byte> lanes)
    {
        if (lanes[0] >= 16) return false;
        for (var index = 1; index < 16; index++)
        {
            if (lanes[index] != lanes[0] + index) return false;
        }
        return true;
    }

    private static bool Interleave(ReadOnlySpan<byte> lanes)
    {
        var low = BitConverter.ToUInt64(lanes[..8]);
        var high = BitConverter.ToUInt64(lanes[8..]);
        foreach (var known in Interleaves)
        {
            if (known.Low == low && known.High == high) return true;
        }
        return false;
    }
}
