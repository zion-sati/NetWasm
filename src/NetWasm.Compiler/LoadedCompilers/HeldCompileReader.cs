// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.LoadedCompilers;

internal sealed class HeldCompileReader(
    ILastCompilationInputReader inputs,
    IUnitKeptCompileLoader keptCompiles,
    IKeptFunctionIndexReader functions,
    ILastPlanReader plans) : IHeldCompileReader
{
    private readonly ILastCompilationInputReader _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
    private readonly IUnitKeptCompileLoader _keptCompiles = keptCompiles ?? throw new ArgumentNullException(nameof(keptCompiles));
    private readonly IKeptFunctionIndexReader _functions = functions ?? throw new ArgumentNullException(nameof(functions));
    private readonly ILastPlanReader _plans = plans ?? throw new ArgumentNullException(nameof(plans));

    public HeldCompile? Read(CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (_inputs.Read(options) is not { } last || _keptCompiles.Load(last.Directory) is not { } kept || kept.Compile != last.Compile) return null;
        // The plans' bytes are let go once they are decoded.
        return new(last, kept with { Plans = [] }, _functions.Read(kept)) { Plans = _plans.Read(options, last, kept) };
    }
}
