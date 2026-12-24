// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// Finds a body's Roslyn loops in time linear in its branches: each jump's loop comes from the branches back to the
// instruction after it and the first stop at or after its target, both read from the layout. Past the budget's count
// of loops, an instruction's loops are counted in a segment tree, so taking a loop costs the logarithm of the body's
// length. Only checking that a loop has no other way in walks it, and the budget bounds those walks.
internal sealed class RoslynLoopFinder : IRoslynLoopFinder
{
    // The most loops an instruction is in. Real nests are far shallower.
    internal const int MaximumEnclosingLoops = 32;

    public IReadOnlyList<RoslynLoop> Find(MethodBranchLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var candidates = new List<RoslynLoop>();
        for (var jump = 0; jump < layout.Instructions.Length; jump++)
        {
            if (Candidate(layout, jump) is { } loop) candidates.Add(loop);
        }
        // So few loops leave every instruction under the budget, and they are in the order of their jumps already.
        if (candidates.Count <= MaximumEnclosingLoops)
        {
            return [.. candidates.Where(loop => !EnteredElsewhere(layout.Sources, loop.Jump, loop.End))];
        }

        // The shortest first, so an instruction's innermost loops take its budget. A loop entered elsewhere still takes
        // its share, as finding that out walks it.
        var depths = new Depths(layout.Instructions.Length);
        var loops = new List<RoslynLoop>();
        foreach (var loop in candidates.OrderBy(static loop => loop.End - loop.Jump))
        {
            if (depths.Deepest(loop.Jump, loop.End) >= MaximumEnclosingLoops) continue;
            depths.Enter(loop.Jump, loop.End);
            if (!EnteredElsewhere(layout.Sources, loop.Jump, loop.End)) loops.Add(loop);
        }
        loops.Sort(static (left, right) => left.Jump.CompareTo(right.Jump));
        return loops;
    }

    // A branch from outside the loop (before its entry jump, or after its backward branch) lands in its body or test:
    // the loop has a second way in, so a value computed ahead of its entry jump is not ready on every path.
    private static bool EnteredElsewhere(Dictionary<int, List<int>> sources, int jump, int end)
    {
        for (var index = jump + 1; index <= end; index++)
        {
            if (sources.TryGetValue(index, out var from) && from.Any(source => source < jump || source > end)) return true;
        }
        return false;
    }

    private static RoslynLoop? Candidate(MethodBranchLayout layout, int jump)
    {
        if (layout.Instructions[jump].Operation != CilOperation.Branch || layout.Targets[jump] is var condition && condition <= jump + 1 ||
            !layout.Sources.TryGetValue(jump + 1, out var sources))
        {
            return null;
        }
        foreach (var source in sources)
        {
            if (source < condition) continue;
            return layout.Stops[condition] < source ? null : new RoslynLoop(jump, condition, source);
        }
        return null;
    }

    // How many taken loops each instruction is in: a segment tree whose nodes hold the largest count in their range,
    // with what was added to the whole range at the node itself, so a range's largest count and adding one over a
    // range both cost the logarithm of the length.
    internal sealed class Depths(int length)
    {
        private readonly int[] _deepest = new int[4 * length];
        private readonly int[] _added = new int[4 * length];

        internal int Deepest(int first, int last) => Deepest(1, 0, length - 1, first, last);

        internal void Enter(int first, int last) => Enter(1, 0, length - 1, first, last);

        private int Deepest(int node, int low, int high, int first, int last)
        {
            if (last < low || high < first) return 0;
            if (first <= low && high <= last) return _deepest[node];
            var middle = (low + high) / 2;
            return _added[node] + Math.Max(
                Deepest(2 * node, low, middle, first, last), Deepest(2 * node + 1, middle + 1, high, first, last));
        }

        private void Enter(int node, int low, int high, int first, int last)
        {
            if (last < low || high < first) return;
            if (first <= low && high <= last)
            {
                _deepest[node]++;
                _added[node]++;
                return;
            }
            var middle = (low + high) / 2;
            Enter(2 * node, low, middle, first, last);
            Enter(2 * node + 1, middle + 1, high, first, last);
            _deepest[node] = _added[node] + Math.Max(_deepest[2 * node], _deepest[2 * node + 1]);
        }
    }
}
