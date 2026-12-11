// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeSwitchPartitioner
{
    // The body's comparisons with typeof and the code each guards; null when it makes none.
    TypeSwitchPartition? Partition(ControlFlowGraph graph);
}
