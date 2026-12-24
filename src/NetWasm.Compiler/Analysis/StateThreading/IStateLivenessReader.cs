// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStateLivenessReader
{
    // For each block, whether each of the locals, in their order, is live where it starts: some path from there reads it
    // before storing it. No handler of the method may use one.
    ImmutableArray<ImmutableArray<bool>> Read(ControlFlowGraph graph, ImmutableArray<int> locals);
}
