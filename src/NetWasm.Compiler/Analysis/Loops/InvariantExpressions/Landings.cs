// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

// The nearest and farthest instruction that branches to each landing, so a run can tell in constant time whether a
// branch from outside it lands on one of its instructions.
internal sealed class Landings
{
    private readonly int[] _nearest;
    private readonly int[] _farthest;

    private Landings(int[] nearest, int[] farthest) => (_nearest, _farthest) = (nearest, farthest);

    internal static Landings Of(Dictionary<int, List<int>> sources, int length)
    {
        var nearest = Enumerable.Repeat(int.MaxValue, length).ToArray();
        var farthest = Enumerable.Repeat(-1, length).ToArray();
        foreach (var (landing, from) in sources)
        {
            nearest[landing] = from.Min();
            farthest[landing] = from.Max();
        }
        return new Landings(nearest, farthest);
    }

    // A branch from before the run's first instruction, or from this instruction or past it, lands here.
    internal bool FromOutside(int index, int first) => _nearest[index] < first || _farthest[index] >= index;
}
