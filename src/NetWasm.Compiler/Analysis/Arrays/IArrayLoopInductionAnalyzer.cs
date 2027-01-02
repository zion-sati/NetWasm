// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

// A counted loop `for (index = c; index + Lookahead < bound; index++)` whose
// bound is an array's length, ArrayLocal's, or an int local the loop leaves
// alone, LengthLocal, as a split span's length is; the other is -1.
internal sealed record ArrayLoopInduction(
    int IndexLocal,
    int ArrayLocal,
    int GuardBlock,
    int BodyEntryBlock,
    int IncrementOffset,
    ImmutableHashSet<int> LoopBlocks)
{
    // The guard tests index + Lookahead against the length, so every element
    // from index to index + Lookahead is in bounds.
    public int Lookahead { get; init; }

    public int LengthLocal { get; init; } = -1;

    // c, the index's value on every entry to the loop.
    public int Initial { get; init; }

    // Whether the evaluation stack is empty where the guard starts; the caller of an inlined loop may hold values there,
    // as `total += Sum(values)` holds total.
    public bool StartsOnEmptyStack { get; init; } = true;
}

internal interface IArrayLoopInductionAnalyzer
{
    ImmutableArray<ArrayLoopInduction> Analyze(ValidatedControlFlowGraph controlFlow);
}
