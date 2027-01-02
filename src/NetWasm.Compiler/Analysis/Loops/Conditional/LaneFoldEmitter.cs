// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// Each fold's code, by what its addition does with its value and with a sum past the local's range.
internal sealed class LaneFoldEmitter(
    ILaneFoldEmitter checkedFolds,
    ILaneFoldEmitter checkedLongFolds,
    ILaneFoldEmitter checkedWideFolds,
    ILaneFoldEmitter wideFolds,
    ILaneFoldEmitter wrappingFolds) : ILaneFoldEmitter
{
    private readonly ILaneFoldEmitter _checkedFolds = checkedFolds ?? throw new ArgumentNullException(nameof(checkedFolds));
    private readonly ILaneFoldEmitter _checkedLongFolds = checkedLongFolds ?? throw new ArgumentNullException(nameof(checkedLongFolds));
    private readonly ILaneFoldEmitter _checkedWideFolds = checkedWideFolds ?? throw new ArgumentNullException(nameof(checkedWideFolds));
    private readonly ILaneFoldEmitter _wideFolds = wideFolds ?? throw new ArgumentNullException(nameof(wideFolds));
    private readonly ILaneFoldEmitter _wrappingFolds = wrappingFolds ?? throw new ArgumentNullException(nameof(wrappingFolds));

    public LaneFoldCode Emit(ElementwiseVectorCode code, GuardedFold fold, int mask)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(fold);
        var emitter = fold switch
        {
            { Checked: true, Widens: true } => _checkedWideFolds,
            { Checked: true } => code.Lane.StackKind == CliValueKind.I8 ? _checkedLongFolds : _checkedFolds,
            { Widens: true } => _wideFolds,
            _ => _wrappingFolds,
        };
        return emitter.Emit(code, fold, mask);
    }
}
