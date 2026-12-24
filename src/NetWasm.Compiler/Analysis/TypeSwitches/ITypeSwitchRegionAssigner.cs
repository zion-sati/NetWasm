// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeSwitchRegionAssigner
{
    // Each block's innermost region, numbered from 1 (0 for none). guarded: the block each comparison guards, to that
    // comparison's index; a region is the guarded block and every block it dominates.
    int[] Assign(ControlFlowGraph graph, DominatorTree tree, IReadOnlyDictionary<int, int> guarded);
}
