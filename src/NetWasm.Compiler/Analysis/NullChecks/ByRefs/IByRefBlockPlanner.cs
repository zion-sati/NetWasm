// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal interface IByRefBlockPlanner
{
    // Plans the block's accesses from what it starts knowing, which becomes what it ends knowing.
    void Plan(ValidatedControlFlowGraph controlFlow, BasicBlock block, ByRefBlockState state, ByRefMethodFacts facts, ByRefEvidence evidence);
}
