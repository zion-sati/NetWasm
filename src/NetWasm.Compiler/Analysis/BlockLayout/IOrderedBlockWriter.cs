// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.BlockLayout;

internal interface IOrderedBlockWriter
{
    // The graph's body with these blocks in this order, and no others.
    CilMethodBody Write(ControlFlowGraph graph, ImmutableArray<int> order);
}
