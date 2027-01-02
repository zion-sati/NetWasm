// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal interface IStartupSnapshotSelector
{
    /// <summary>Whether a module whose runtime setup registers this many types starts from a snapshot.</summary>
    bool Selects(StartupSnapshotPolicy policy, int registeredTypes);
}
