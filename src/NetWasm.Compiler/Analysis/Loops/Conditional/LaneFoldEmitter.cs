// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// Each fold's code, by what its addition does with its value and with a sum past the local's range.
internal sealed class LaneFoldEmitter(ILaneFoldEmitter checkedFolds, ILaneFoldEmitter wideFolds, ILaneFoldEmitter wrappingFolds) : ILaneFoldEmitter
{
    private readonly ILaneFoldEmitter _checkedFolds = checkedFolds ?? throw new ArgumentNullException(nameof(checkedFolds));
    private readonly ILaneFoldEmitter _wideFolds = wideFolds ?? throw new ArgumentNullException(nameof(wideFolds));
    private readonly ILaneFoldEmitter _wrappingFolds = wrappingFolds ?? throw new ArgumentNullException(nameof(wrappingFolds));

    public LaneFoldCode Emit(ElementwiseVectorCode code, GuardedFold fold, int mask)
    {
        ArgumentNullException.ThrowIfNull(fold);
        var emitter = fold switch
        {
            { Checked: true } => _checkedFolds,
            { Widens: true } => _wideFolds,
            _ => _wrappingFolds,
        };
        return emitter.Emit(code, fold, mask);
    }
}
