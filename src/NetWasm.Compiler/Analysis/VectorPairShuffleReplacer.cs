// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// PackedSimd.Shuffle by constant indices: one ShufflePairConstant, whose operand is the indices themselves. An index past 31
// throws when the call runs, so the call stays.
internal sealed class VectorPairShuffleReplacer : IConstantShuffleReplacer
{
    private const int Lanes = 32;

    public CilInstruction? Replace(CilInstruction call, ConstantShuffle shuffle)
    {
        ArgumentNullException.ThrowIfNull(call);
        return Enumerable.Range(0, 16).All(lane => shuffle.Indices[lane] < Lanes)
            ? call with { Operation = CilOperation.ShufflePairConstant, Operand = shuffle.Indices }
            : null;
    }
}
