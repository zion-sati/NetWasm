// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Ranges;

// A block comes after all that lead to it, and a loop's blocks stand together, its header first, before what follows the
// loop, as do those of each loop inside it (F. Bourdoncle's weak topological order). So a loop's ranges settle before they
// go on, and nothing that comes later sends a block's successors through again. The order of the blocks' indices doesn't do
// that: a loop's copy stands at the method's end and leads back into its middle. Nor does any depth-first order, which can
// put what follows a loop before the loop's body.
internal sealed class RangeBlockOrderer(ILoopHeaderFinder headers) : IRangeBlockOrderer
{
    private readonly ILoopHeaderFinder _headers = headers ?? throw new ArgumentNullException(nameof(headers));

    public ImmutableArray<int> Order(BlockWalk walk)
    {
        ArgumentNullException.ThrowIfNull(walk);
        var headers = _headers.Find(walk);
        // The walk leaves a block, or a loop by its header, after all it leads to: the last one left comes first.
        var pending = new Stack<int>();
        var inside = new Dictionary<int, List<int>>();
        foreach (var block in walk.Left)
        {
            if (!headers.TryGetValue(block, out var header))
            {
                pending.Push(block);
                continue;
            }
            if (!inside.TryGetValue(header, out var blocks)) inside[header] = blocks = [];
            blocks.Add(block);
        }
        var order = ImmutableArray.CreateBuilder<int>(walk.Left.Length);
        while (pending.TryPop(out var block))
        {
            order.Add(block);
            foreach (var member in inside.GetValueOrDefault(block, [])) pending.Push(member);
        }
        return order.ToImmutable();
    }
}
