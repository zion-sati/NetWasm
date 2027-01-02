// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IEnumListJoiner
{
    // The plans of a program whose enums are those of the list; null when no edit changed them.
    UnitPlans Join(UnitPlans plans, AppendedLayout? enums);
}
