// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

internal interface IExceptionalDominanceAnalyzer
{
    // The dominator tree of the graph's reachable blocks over their normal and exceptional edges.
    DominatorTree Analyze(ControlFlowGraph graph);
}
