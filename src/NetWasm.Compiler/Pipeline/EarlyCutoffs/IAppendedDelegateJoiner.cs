// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAppendedDelegateJoiner
{
    /// <summary>The last compile's plans with the functions that call the delegates of these types.</summary>
    UnitPlans Join(UnitPlans plans, ImmutableArray<AppendedDelegate> delegates);
}
