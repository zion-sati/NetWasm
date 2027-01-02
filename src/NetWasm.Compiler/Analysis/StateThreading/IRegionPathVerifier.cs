// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IRegionPathVerifier
{
    // Whether the method split by its state can keep its protected regions where they are.
    bool Verify(ControlFlowGraph graph, StatePaths paths);
}
