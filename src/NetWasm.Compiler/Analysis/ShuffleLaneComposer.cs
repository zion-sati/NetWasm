// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The byte lanes of a shuffle by constant indices: byte lane b of lane j reads byte index * size + b % size of the vector, or
// zero (16) when the index, as an unsigned number of the lane's width, is past the last lane. This is the immediate of Wasm's
// i8x16.shuffle.
internal sealed class ShuffleLaneComposer : IShuffleLaneComposer
{
    public CilOperand.VectorBytes Compose(CilOperand.VectorBytes indices, int laneSize)
    {
        var lanes = 16 / laneSize;
        long low = 0, high = 0;
        for (var lane = 0; lane < 16; lane++)
        {
            var first = lane / laneSize * laneSize;
            ulong index = 0;
            for (var part = laneSize - 1; part >= 0; part--)
            {
                index = index << 8 | indices[first + part];
            }
            var source = index < (ulong)lanes ? (long)index * laneSize + lane % laneSize : 16;
            if (lane < 8) low |= source << (lane * 8);
            else high |= source << ((lane - 8) * 8);
        }
        return new(low, high);
    }
}
