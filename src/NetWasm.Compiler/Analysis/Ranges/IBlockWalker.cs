// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface IBlockWalker
{
    // Walks the blocks the roots lead to, depth first.
    BlockWalk Walk(ControlFlowGraph graph, IEnumerable<int> roots);
}
