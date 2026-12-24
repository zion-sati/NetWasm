// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStatePathWriter
{
    // The method's body with a block's code for each point its paths reach.
    CilMethodBody Write(ControlFlowGraph graph, StatePaths paths);
}
