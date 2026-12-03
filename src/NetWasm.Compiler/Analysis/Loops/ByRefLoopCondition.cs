// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// Reads a counted loop's condition and its counter's one update: the local that counts, where the body's reads see a
// counter value the condition bounds, and that range; null for a loop of another shape.
internal interface IByRefLoopConditionReader
{
    ByRefLoopCondition? Read(ByRefLoop loop);
}

// A loop entered at its condition: the instructions from Head to Back (its back edge), the condition from Condition, and
// the offsets branches reach (Targets), so a reader can tell that nothing enters an update part way through.
internal sealed record ByRefLoop(CilMethodBody Body, int Head, int Condition, int Back, IReadOnlySet<int> Targets);

// What a loop proves about its counter where its body reads. The counter is a local the loop writes once, by Update (its
// first instruction to its store). Every read from ReadsFrom up to ReadsTo sees a counter value from Lowest to Highest,
// each an expression (Base, which pushes an int or native int of the counter's kind) plus a constant Offset; Bound holds
// the condition's own expression of constants and variables, which the versioner checks the loop leaves alone; Failure
// pushes an int, 1 where that proof does not hold on entry, and is empty where it always holds. Highest + k never passes
// int.MaxValue while HighestOffset + k <= 0, as Highest itself cannot.
internal sealed record ByRefLoopCondition(
    int Counter,
    int UpdateFrom,
    int UpdateTo,
    int ReadsFrom,
    int ReadsTo,
    ImmutableArray<CilInstruction> Bound,
    ImmutableArray<CilInstruction> LowestBase,
    int LowestOffset,
    ImmutableArray<CilInstruction> HighestBase,
    int HighestOffset,
    ImmutableArray<CilInstruction> Failure);
