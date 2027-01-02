// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// `push` is what the loads the finder of the blocks reads begin with. A body without it has none.
internal sealed class RareBlockLoopFinder(
    IMethodBranchLayoutReader layouts, IRoslynLoopFinder loops, IRareBlockFinder blocks, CilOperation push) : IRareBlockLoopFinder
{
    private readonly IMethodBranchLayoutReader _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRoslynLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IRareBlockFinder _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));

    public RareBlockLoops? Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // A protected block's code stays together. The integer checks are proven later.
        if (!body.ExceptionRegions.IsEmpty || body.IntegerCheckProof is not null || !Contains(body, push) || !Contains(body, CilOperation.Call))
        {
            return null;
        }
        var layout = _layouts.Read(body);
        var handlers = new bool[body.Instructions.Length];
        ImmutableArray<RareBlockLoop> found = [.. _loops.Find(layout).Select(loop => _blocks.Find(layout, handlers, loop)).OfType<RareBlockLoop>()];
        return found.IsEmpty ? null : new(layout, found);
    }

    private static bool Contains(CilMethodBody body, CilOperation operation) =>
        body.Instructions.Any(instruction => instruction.Operation == operation);
}
