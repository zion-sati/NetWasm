// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// x = checked(x + (long)value): a loop runs fewer than 2^31 iterations and no term is further than 2^31 from 0, so no sum of
// some of them is further than 2^62, and only a sum that started near an end of a long's range may overflow.
internal sealed class CheckedWideLaneFoldEmitter(ILaneFoldEmitter plain, ILongSumStartEmitter starts) : ILaneFoldEmitter
{
    private readonly ILaneFoldEmitter _plain = plain ?? throw new ArgumentNullException(nameof(plain));
    private readonly ILongSumStartEmitter _starts = starts ?? throw new ArgumentNullException(nameof(starts));

    public LaneFoldCode Emit(ElementwiseVectorCode code, GuardedFold fold, int mask)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(fold);
        var folded = _plain.Emit(code, fold, mask);
        var emitted = new EmittedCode(code);
        _starts.Emit(code, fold.Fold.Local);
        return folded with { Test = emitted.Take() };
    }
}
