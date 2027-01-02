// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Merging;

namespace NetWasm.Compiler.ComponentModel.HotReload;

internal interface IFunctionSlotPlanner
{
    // Fails a module that cannot be given a table for these functions.
    FunctionSlotPlan Plan(WasmMergeModule module, ImmutableArray<int> slotted, int reservedSlots);
}
