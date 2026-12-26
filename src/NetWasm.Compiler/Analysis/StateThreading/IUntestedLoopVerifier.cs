// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IUntestedLoopVerifier
{
    // Whether the method split by its state keeps whole each loop that does not test the state.
    bool Verify(ControlFlowGraph graph, StatePaths paths);
}
