// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface ITypeComparisonGuardFinder
{
    // The block a comparison's equal edge leads to, when the comparison guards it: that block has the comparison's
    // block as its only predecessor and immediate dominator. blockOf: each instruction's block, by index.
    int? Find(ControlFlowGraph graph, DominatorTree tree, TypeComparisonSite site, IReadOnlyList<int> blockOf);
}
