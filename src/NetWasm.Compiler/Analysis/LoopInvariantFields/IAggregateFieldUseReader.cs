// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.LoopInvariantFields;

internal interface IAggregateFieldUseReader
{
    // What the body does with each local address it takes.
    AggregateFieldUses Read(ControlFlowGraph graph);
}
