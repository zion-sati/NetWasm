// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.BlockLayout;

internal interface ILoopEntryFinder
{
    // The loops whose header each block that goes back to it could run a copy of, to go on to the inner loop.
    IEnumerable<LoopEntry> Find(ControlFlowGraph graph);
}
