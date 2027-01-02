// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IAppendedTypeJoiner
{
    // The plans of the last full compile with types edits have added since. Objects of any of them may be in the running program.
    UnitPlans Join(UnitPlans plans, ImmutableArray<AppendedType> types);
}
