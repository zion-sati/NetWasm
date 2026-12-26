// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface ISingleEntryLoopProver
{
    // Whether every loop of the graph is entered at one block.
    bool Prove(ControlFlowGraph graph);
}
