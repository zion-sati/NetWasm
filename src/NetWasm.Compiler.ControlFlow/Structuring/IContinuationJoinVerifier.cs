// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface IContinuationJoinVerifier
{
    // Whether a dispatcher for the group's targets can end before the block where they meet.
    bool Verify(ControlFlowGraph graph, PendingContinuationDispatcher pending, int join);
}
