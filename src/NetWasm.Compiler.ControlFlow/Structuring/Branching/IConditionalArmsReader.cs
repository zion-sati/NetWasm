// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// The arms of the conditional branch a block ends with, or null when it ends with something else.
internal interface IConditionalArmsReader
{
    ConditionalArms? Read(ControlFlowGraph graph, BasicBlock block);
}
