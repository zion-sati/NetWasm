// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.Barebones;

// Runs wasm-opt on a barebones module, which no later step links and optimizes.
internal sealed class BarebonesModuleOptimizer(
    IWasmOptimizationSettingsResolver settings,
    IComponentPackageWorkspaceFactory workspaces,
    IByteFileWriter writer,
    IByteFileReader reader,
    IComponentCoreModuleOptimizer optimizer) : IBarebonesModuleOptimizer
{
    private readonly IWasmOptimizationSettingsResolver _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly IComponentPackageWorkspaceFactory _workspaces =
        workspaces ?? throw new ArgumentNullException(nameof(workspaces));
    private readonly IByteFileWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IByteFileReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IComponentCoreModuleOptimizer _optimizer = optimizer ?? throw new ArgumentNullException(nameof(optimizer));

    public byte[] Optimize(byte[] module, CompilerOptions options, bool exceptions)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(options);
        var resolved = _settings.Resolve(options.Optimization, options.OptimizationOverrides);
        using var workspace = _workspaces.Create(
            Path.Combine(options.IntermediateOutputPath ?? Path.GetTempPath(), "barebones.wasm"));
        var optimized = Path.Combine(workspace.TemporaryDirectory, "optimized.wasm");
        _writer.Write(workspace.LinkedModulePath, module);
        // The program may use every address, so an offset is never folded past a low one, and similar functions are not merged,
        // which would call them through references that not every engine has.
        _optimizer.Optimize(
            workspace.LinkedModulePath,
            optimized,
            options.Target == WasmTarget.Wasm64 ? ComponentTarget.Wasm64Wasi03 : ComponentTarget.Wasm32Wasi03,
            resolved.BackendPreset,
            resolved.Converge,
            loopBranchLayout: resolved.LoopBranchLayout,
            commutativeOperandOrder: resolved.CommutativeOperandOrder,
            // A stack that ran out is found by the access that traps.
            loopValueHolding: resolved.LoopValueHolding == LoopValueHoldingPolicy.Disabled
                ? LoopValueHoldingPolicy.Disabled
                : LoopValueHoldingPolicy.InnermostLoopsKeepingTraps,
            relaxedSimd: resolved.RelaxedSimd,
            functionEffects: exceptions);
        return _reader.Read(optimized);
    }
}
