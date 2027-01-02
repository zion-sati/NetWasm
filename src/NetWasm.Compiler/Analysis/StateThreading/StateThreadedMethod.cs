// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A method whose state is being threaded: its graph, the locals that hold the state (one the method sets and the ones it
// copies it to), and the cases of its switches.
internal sealed record StateThreadedMethod(ControlFlowGraph Graph, ImmutableArray<int> Locals, SwitchCases Cases)
{
    // Those of the locals whose stores stay: the ones a handler or a filter uses, for it to read, and all of them where one
    // counts, which is read where no path settles it.
    public ImmutableHashSet<int> Stored { get; init; } = [];

    // The offsets of the stores that count.
    public ImmutableHashSet<int> Counting { get; init; } = [];
}
