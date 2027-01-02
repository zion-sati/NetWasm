// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

/// <summary>The plans that are held already, where they are those of the last compile. Others are let go before the new ones are decoded.</summary>
internal sealed class HeldLastPlanReader(HeldCompileSlot slot, ILastPlanReader decoder) : ILastPlanReader
{
    private readonly HeldCompileSlot _slot = slot ?? throw new ArgumentNullException(nameof(slot));
    private readonly ILastPlanReader _decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));

    public HeldPlans? Read(CompilerOptions options, LastCompilationInputs last, UnitKeptCompile kept)
    {
        ArgumentNullException.ThrowIfNull(kept);
        if (_slot.Plans?.Compile == kept.Compile) return _slot.Plans;
        _slot.Plans = null;
        return _slot.Plans = _decoder.Read(options, last, kept);
    }
}
