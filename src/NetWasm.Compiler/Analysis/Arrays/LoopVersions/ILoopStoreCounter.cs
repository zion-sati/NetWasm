// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal interface ILoopStoreCounter
{
    // How many times the loop's blocks store each local they store.
    IReadOnlyDictionary<int, int> Count(ControlFlowGraph graph, ArrayLoopInduction loop);
}
