// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.ValueSets;

// A method the flow reached, and which of its blocks can run.
internal sealed record ValueFlowMethod(ManagedMethodBody Body, ValueFlowSummary Summary, bool[] Runs)
{
    // By block, the instruction a running block waits for: nothing found so far lets it end. Null where the block's end is
    // reached, and for a block that does not run.
    public ValueEnding?[] Waiting { get; } = new ValueEnding?[Runs.Length];

    // Whether the block runs to its end.
    public bool Ends(int block) => Runs[block] && Waiting[block] is null;

    // Whether the block's instruction at the offset runs: the one the block waits for does.
    public bool Reaches(int block, int offset) => Runs[block] && (Waiting[block] is not { } waiting || offset <= waiting.Offset);
}

// What one run of the flow found.
internal sealed record ValueFlowResult(ValueFlowGraph Graph, IReadOnlyCollection<ValueFlowMethod> Methods);
