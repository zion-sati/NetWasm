// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

// The innermost cleanup handler around each endfinally, found by one sweep.
internal sealed class CleanupEndFinder : ICleanupEndFinder
{
    public IReadOnlyList<IReadOnlyList<BasicBlock>> Find(
        ImmutableArray<CilExceptionRegion> regions, IReadOnlyList<BasicBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        var ends = new List<BasicBlock>[regions.Length];
        for (var index = 0; index < regions.Length; index++) ends[index] = [];
        var cleanups = Enumerable.Range(0, regions.Length)
            .Where(index => regions[index].Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault)
            .OrderBy(index => regions[index].HandlerOffset)
            .ToArray();
        var open = new List<int>();
        var next = 0;
        foreach (var block in blocks.Where(block => block.Terminator.Operation == CilOperation.EndFinally)
                     .OrderBy(block => block.Terminator.Offset))
        {
            var offset = block.Terminator.Offset;
            while (next < cleanups.Length && regions[cleanups[next]].HandlerOffset <= offset) open.Add(cleanups[next++]);
            open.RemoveAll(index => regions[index].HandlerOffset + regions[index].HandlerLength <= offset);
            // The open handlers start at or before the endfinally and end after it: each holds it.
            var holding = open.ToArray();
            if (holding.Length == 0) continue;
            var shortest = holding.Min(index => regions[index].HandlerLength);
            foreach (var index in holding)
            {
                if (regions[index].HandlerLength == shortest) ends[index].Add(block);
            }
        }
        return ends;
    }
}
