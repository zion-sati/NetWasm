// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// The blocks control enters other than by an edge, each once: the method's first, and the first of each reachable handler
// and filter, in the order of the method's regions.
internal interface IEntryStackFinder
{
    ImmutableArray<BlockEntryStack> Find(ControlFlowGraph graph);
}
