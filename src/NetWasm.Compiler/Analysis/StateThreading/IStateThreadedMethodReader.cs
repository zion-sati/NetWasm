// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStateThreadedMethodReader
{
    // What threading the state these locals hold needs to know of the method.
    StateThreadedMethod Read(ControlFlowGraph graph, ImmutableArray<int> locals);
}
