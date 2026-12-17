// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Makes control flow reducible by copying, for each cycle entered at more than one block, the part of it reached from
// all but one of those entries (controlled node splitting), so labels can place every block without a dispatcher.
// Null when that would copy more code than a small budget allows, or a block entered with values on the stack.
internal interface IIrreducibleCycleSplitter
{
    IrreducibleCycleSplit? Split(IrreducibleCycleSplitRequest request);
}

// The graph to split, its blocks numbered from 0: Successors[block] in the order the block's terminator names them (a
// conditional branch's target first), Instructions[block] its instruction count and EntersWithValues[block] whether
// values are on the stack when it starts. Blocks the entry does not reach are left as they are.
internal sealed record IrreducibleCycleSplitRequest(
    int Entry,
    ImmutableArray<ImmutableArray<int>> Successors,
    ImmutableArray<int> Instructions,
    ImmutableArray<bool> EntersWithValues);

// The split graph, its nodes numbered from 0: the request's blocks keep their numbers, and each node after them is a
// copy of the block Origins names. A node's successors keep the order of its origin's.
internal sealed record IrreducibleCycleSplit(
    ImmutableArray<int> Origins,
    ImmutableArray<ImmutableArray<int>> Successors);
