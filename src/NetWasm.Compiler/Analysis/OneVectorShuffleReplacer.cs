// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Vector128.Shuffle and ShuffleNative by constant indices: one ShuffleConstant holding the byte lanes. The general shuffle
// builds its indices lane by lane, clamps them, scales them to bytes and swizzles; Binaryen folds that to a swizzle by a
// constant, which Wasmtime runs as two constant loads, a saturating add and a pshufb on x64, where the immediate shuffle is
// one pshufd for a lane permutation.
//
// An index past the last lane reads zero, as Shuffle defines; so does one of ShuffleNative, which may read anything there.
internal sealed class OneVectorShuffleReplacer(IShuffleLaneComposer lanes) : IConstantShuffleReplacer
{
    private readonly IShuffleLaneComposer _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));

    public CilInstruction? Replace(CilInstruction call, ConstantShuffle shuffle)
    {
        ArgumentNullException.ThrowIfNull(call);
        return call with
        {
            Operation = CilOperation.ShuffleConstant,
            Operand = _lanes.Compose(shuffle.Indices, shuffle.LaneSize),
        };
    }
}
