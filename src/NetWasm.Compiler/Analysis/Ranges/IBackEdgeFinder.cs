// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface IBackEdgeFinder
{
    // The edges by which a depth-first walk from the roots reaches a block again while inside it.
    IReadOnlySet<(int From, int To)> Find(ControlFlowGraph graph, IEnumerable<int> roots);
}
