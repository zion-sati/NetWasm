// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal interface IStoreBlockIndexer
{
    // Where in the dominator tree's walk the blocks that store each slot are.
    StoreBlockIndex Index(ControlFlowGraph graph, IReadOnlyDictionary<Slot, List<int>> stores, int[] blockOf);
}
