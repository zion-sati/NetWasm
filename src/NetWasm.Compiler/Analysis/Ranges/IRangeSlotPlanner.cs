// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface IRangeSlotPlanner
{
    // The method's slots and what each can hold, or null for a method too large to follow.
    RangeSlotPlan? Plan(ControlFlowGraph graph);
}
