// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal interface IIdleStartPlanner
{
    // The first region whose fault or finally handler does nothing for the code the region starts with, that code and the rest taken
    // apart, or null.
    RegionSplit? Plan(ControlFlowGraph graph);
}
