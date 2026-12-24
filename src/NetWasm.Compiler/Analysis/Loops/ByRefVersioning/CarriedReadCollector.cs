// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal sealed class CarriedReadCollector(ICounterInitialValueReader initialValues) : ICarriedReadCollector
{
    private readonly ICounterInitialValueReader _initialValues = initialValues ?? throw new ArgumentNullException(nameof(initialValues));

    // The candidates a loop holds, each with what rides along with the loop's own test (its own reads and those of the
    // loops it holds in turn), when every loop it holds lies wholly where its reads see its counter's range (between
    // ReadsFrom and ReadsTo, which its counter's update and its condition are not), and every candidate among them is
    // entered only by the jump before its head, with its counter set to a constant just before that jump (Initial), and
    // reads no variable the outer loop writes, but for that counter, in its range or its reads' references; null
    // otherwise. A candidate the outer loop's test cannot carry would lose its own test in the outer loop's copy.
    public List<(ByRefCandidate Candidate, List<ByRefInnerReads> Inners)>? Collect(
        ImmutableArray<CilInstruction> instructions,
        List<ByRefCandidate> candidates,
        int head,
        int back,
        ByRefLoopCondition range,
        List<(int Target, int Source)> nested,
        HashSet<(bool Argument, int Index)> written,
        HashSet<int> targets)
    {
        if (nested.Any(edge => edge.Target < range.ReadsFrom || edge.Source >= range.ReadsTo)) return null;
        var held = new List<(ByRefCandidate, List<ByRefInnerReads>)>();
        foreach (var candidate in candidates.Where(candidate => candidate.Head > head && candidate.Back < back))
        {
            if (candidate.Entries.Count != 0 || _initialValues.Read(instructions, candidate.Head - 1, candidate.Counter.Counter, targets) is not { } initial)
            {
                return null;
            }
            List<ByRefInnerReads> carried = [new(candidate.Counter, candidate.Reads, initial), .. candidate.Inners];
            if (carried.Any(inner => inner.Counter.LowestBase.Concat(inner.Counter.HighestBase).Concat(inner.Counter.Failure)
                    .Concat(inner.Reads.Select(read => instructions[read.Base]))
                    .Any(instruction => ByRefInstructions.Key(instruction) is { } variable && variable != (false, inner.Counter.Counter) && written.Contains(variable))))
            {
                return null;
            }
            held.Add((candidate, carried));
        }
        return held;
    }
}
