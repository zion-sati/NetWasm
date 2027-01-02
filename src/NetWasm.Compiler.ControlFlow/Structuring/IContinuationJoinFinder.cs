// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// The block after a group's dispatcher where the code of all its targets goes on, or null.
internal interface IContinuationJoinFinder
{
    int? Find(ControlFlowGraph graph, PendingContinuationDispatcher pending);
}
