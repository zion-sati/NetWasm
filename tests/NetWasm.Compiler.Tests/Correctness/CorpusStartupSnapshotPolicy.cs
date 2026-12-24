// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Tests.Correctness;

// Whether a corpus compile at a level leaves its setup for the build to run: what the product decides for that level.
internal sealed class CorpusStartupSnapshotPolicy(IWasmOptimizationSettingsResolver settings) : ICorpusStartupSnapshotPolicy
{
    private readonly IWasmOptimizationSettingsResolver _settings = settings ?? throw new ArgumentNullException(nameof(settings));

    public bool Uses(FinalWasmOptimization optimization) =>
        _settings.Resolve(optimization, null).StartupSnapshot != StartupSnapshotPolicy.Disabled;
}
