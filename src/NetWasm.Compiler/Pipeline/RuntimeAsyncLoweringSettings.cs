// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline;

internal static class RuntimeAsyncLoweringSettings
{
    // How a compile's settings have the runtime async lowering write its bodies. Every reader whose bodies reachability
    // or emission sees takes the same answer, so the program reaches the marker exactly when its bodies call it.
    public static RuntimeAsyncLowering RuntimeAsyncLowering(this WasmOptimizationSettings settings) => new(
        WholeProgramSuspension: settings.RuntimeAsyncSuspension == RuntimeAsyncSuspensionPolicy.WholeProgram,
        MarksSuspendPaths: settings.SuspendPathOutlining == SuspendPathOutliningPolicy.Outlined);
}
