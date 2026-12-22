// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// The dispatcher a branch whose arms overlap is structured as.
internal interface IBranchDispatcherPlanner
{
    BranchDispatcher Plan(ControlFlowStructuringState state, int block, PlannedBranch branch);
}
