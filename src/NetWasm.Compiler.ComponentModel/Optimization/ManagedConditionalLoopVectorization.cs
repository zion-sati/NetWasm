// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Optimization;

/// <summary>Overrides the level's choice of <see cref="ConditionalLoopVectorizationPolicy"/>.</summary>
public enum ManagedConditionalLoopVectorization
{
    Auto,
    Disabled,
    Enabled,
}
