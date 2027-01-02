// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

/// <summary>Whether the module ships with the memory that runtime setup leaves behind, instead of running setup in each instance.</summary>
public enum StartupSnapshotPolicy
{
    Disabled,

    /// <summary>In programs whose setup is long enough for a snapshot to save time.</summary>
    WorthwhileRuntimeSetup,

    /// <summary>In every program.</summary>
    RuntimeSetup,
}
