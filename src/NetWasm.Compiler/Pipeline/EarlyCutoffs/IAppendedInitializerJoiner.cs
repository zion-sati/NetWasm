// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAppendedInitializerJoiner
{
    // The plans of a program that has the static constructors edits added, as if its compile had planned them.
    UnitPlans Join(UnitPlans plans, ImmutableArray<AppendedInitializer> initializers);
}
