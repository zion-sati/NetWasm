// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

internal interface IDominatingStoreProver
{
    // The accesses whose slot's one constructed store ran before the block that loaded the value.
    IEnumerable<int> Prove(ControlFlowGraph graph, IReadOnlyList<UnprovenReceiver> unproven, IReadOnlyDictionary<Slot, int> constructedStores);
}
