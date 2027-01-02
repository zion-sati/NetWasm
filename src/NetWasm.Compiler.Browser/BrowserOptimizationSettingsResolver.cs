// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Browser;

// The browser compiler's settings: the SDK's, but never a startup snapshot, as its toolchain has no wasm-ctor-eval to
// make one with.
internal sealed class BrowserOptimizationSettingsResolver(IWasmOptimizationSettingsResolver settings)
    : IWasmOptimizationSettingsResolver
{
    private readonly IWasmOptimizationSettingsResolver _settings = settings ?? throw new ArgumentNullException(nameof(settings));

    public WasmOptimizationSettings Resolve(FinalWasmOptimization preset, WasmOptimizationOverrides? options = null)
    {
        if (options?.StartupSnapshot == ManagedStartupSnapshot.Enabled)
        {
            throw new NotSupportedException("The browser compiler cannot make a startup snapshot; leave it at Auto or Disabled.");
        }
        return _settings.Resolve(preset, options) with { StartupSnapshot = StartupSnapshotPolicy.Disabled };
    }
}
