// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A loop of a method's loop nesting forest, and whether it finishes along with every loop inside it.
internal sealed record LoopFinish(NaturalLoop Loop, bool Finishes);

internal interface ILoopFinishReader
{
    // The forest's loops within the nesting budget, by header: a loop with more levels of loops inside it is left out.
    IReadOnlyDictionary<int, LoopFinish> Read(LoopMethod method, ValidatedControlFlowGraph validated, LoopNestForest forest);
}

// Each loop is its own blocks and its inner loops' (a block in a loop inside it is one whose innermost loop is not
// it), read inner loops first so a loop's inner loops are known when it is. A loop finishes when it does
// (FiniteLoopProver) and so does each loop inside it.
//
// Cost: each loop's own iterations are proven once; the loops inside it are proven on their own. The walks stop at the
// 32 innermost loops around a block, as the loop hoisters' budget does: a loop with more than 32 levels of loops inside
// it is left out, so the work is linear in the method's blocks.
internal sealed class LoopFinishReader(IFiniteLoopProver finiteLoops, IComparedValueRangesFactory comparedRanges) : ILoopFinishReader
{
    // The most levels of loops, itself included, a loop the reader examines has.
    internal const int MaximumNestHeight = 32;

    private readonly IFiniteLoopProver _finiteLoops = finiteLoops ?? throw new ArgumentNullException(nameof(finiteLoops));
    private readonly IComparedValueRangesFactory _comparedRanges =
        comparedRanges ?? throw new ArgumentNullException(nameof(comparedRanges));

    // A block is in a loop inside the given one when its innermost loop is not that one.
    private sealed class NestedBlocks(IReadOnlyDictionary<int, LoopNest> innermost, int header) : IMembership<int>
    {
        public bool Contains(int item) => innermost[item].Header != header;
    }

    public IReadOnlyDictionary<int, LoopFinish> Read(LoopMethod method, ValidatedControlFlowGraph validated, LoopNestForest forest)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(validated);
        ArgumentNullException.ThrowIfNull(forest);
        var compared = _comparedRanges.Create(method.Body, validated);
        var loops = new Dictionary<int, LoopFinish>();
        foreach (var nest in forest.Nests)
        {
            if (nest.Height > MaximumNestHeight) continue;
            var children = nest.Children.Select(child => loops[child.Header]).ToList();
            var loop = new NaturalLoop(nest.Header,
                [.. nest.Own, .. children.SelectMany(static child => child.Loop.Blocks)], new NestedBlocks(forest.Innermost, nest.Header));
            loops[nest.Header] = new LoopFinish(loop,
                children.All(static child => child.Finishes) && _finiteLoops.Finishes(method, loop, compared));
        }
        return loops;
    }
}
