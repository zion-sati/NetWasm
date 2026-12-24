// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstantVectorTestSupport;

// The byte lanes of a shuffle: each lane's index times its size plus the byte's place in the lane, or 16 (zero) for an
// index past the last lane read as an unsigned number of the lane's width.
public sealed class ShuffleLaneComposerTests
{
    [Theory]
    // Create(1, 0, 3, 2) of int lanes swaps each pair of lanes.
    [InlineData(4, new long[] { 1, 0, 3, 2 }, "4 5 6 7 0 1 2 3 12 13 14 15 8 9 10 11")]
    // An index of 4 or -1 is past the last of four lanes.
    [InlineData(4, new long[] { 4, -1, 0, 3 }, "16 16 16 16 16 16 16 16 0 1 2 3 12 13 14 15")]
    [InlineData(2, new long[] { 7, 6, 5, 4, 3, 2, 1, 0 }, "14 15 12 13 10 11 8 9 6 7 4 5 2 3 0 1")]
    // A two-byte index counts its high byte: 0x100 is past the last of eight lanes.
    [InlineData(2, new long[] { 0x100, 3, 2, 1, 0, 7, 6, 5 }, "16 16 6 7 4 5 2 3 0 1 14 15 12 13 10 11")]
    // A byte index is read as a byte: 0x10 is 16, past the last lane.
    [InlineData(1, new long[] { 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0x10 }, "15 14 13 12 11 10 9 8 7 6 5 4 3 2 1 16")]
    [InlineData(8, new long[] { 1, 0 }, "8 9 10 11 12 13 14 15 0 1 2 3 4 5 6 7")]
    [InlineData(8, new long[] { 2, 0 }, "16 16 16 16 16 16 16 16 0 1 2 3 4 5 6 7")]
    public void IndicesBecomeByteLanes(int laneSize, long[] indices, string expected) =>
        Assert.Equal(expected, Lanes(new ShuffleLaneComposer().Compose(Pack(laneSize, indices), laneSize)));

    // The indices as the vector's little-endian bytes, laneSize bytes for each.
    private static CilOperand.VectorBytes Pack(int laneSize, long[] indices)
    {
        long low = 0, high = 0;
        for (var lane = 0; lane < indices.Length; lane++)
        {
            for (var part = 0; part < laneSize; part++)
            {
                var position = (lane * laneSize) + part;
                var value = (long)(byte)(indices[lane] >> (part * 8));
                if (position < 8) low |= value << (position * 8);
                else high |= value << ((position - 8) * 8);
            }
        }
        return new(low, high);
    }
}
