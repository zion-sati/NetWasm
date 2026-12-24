// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

// The checks found in a loop's body: the (start, length) runs and offset ranges to test, the branches they prove, the
// constant indexes that ride along, and each check's block and length, those the copy still makes included.
internal sealed class LoopCheckSet
{
    internal HashSet<(int Start, int Length)> Ranges { get; } = [];

    internal Dictionary<(int Start, int Length, int? Term, bool TermNegated), (int Low, int High)> OffsetRanges { get; } = [];

    internal HashSet<int> Checks { get; } = [];

    internal Dictionary<int, int> FixedRanges { get; } = [];

    internal List<int> FixedChecks { get; } = [];

    internal Dictionary<int, ArrayLoopCheck> Tested { get; } = [];

    // A check the copy still makes against the length.
    internal void Test(LoopCheckCandidate candidate, int length) =>
        Tested[candidate.Instruction.Offset] = ArrayLoopCheck.Of(candidate.Block, length, candidate.Instruction);

    // A check the loop's test proves.
    internal void Prove(LoopCheckCandidate candidate, int length)
    {
        Checks.Add(candidate.Instruction.Offset);
        Test(candidate, length);
    }

    // Takes the index at the added offset into the range of its start, length and term.
    internal void Widen((int Start, int Length, int? Term, bool TermNegated) key, int added) =>
        OffsetRanges[key] = OffsetRanges.TryGetValue(key, out var known)
            ? (Math.Min(known.Low, added), Math.Max(known.High, added))
            : (added, added);

    // A check at a constant index, which holds when the loop's test finds the length above the highest of them.
    internal void Fix(LoopCheckCandidate candidate, int length, int element)
    {
        FixedRanges[length] = Math.Max(FixedRanges.GetValueOrDefault(length), element);
        FixedChecks.Add(candidate.Instruction.Offset);
        Test(candidate, length);
    }
}
