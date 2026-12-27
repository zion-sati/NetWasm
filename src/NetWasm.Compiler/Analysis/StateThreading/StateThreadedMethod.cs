// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A method whose state is being threaded: its graph, the locals that hold the state (one the method sets and the ones it
// copies it to), and the cases of its switches.
internal sealed record StateThreadedMethod(ControlFlowGraph Graph, ImmutableArray<int> Locals, SwitchCases Cases)
{
    // Those of the locals a handler or a filter uses: their stores stay, for it to read.
    public ImmutableHashSet<int> Handled { get; init; } = [];
}
