// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal sealed class EntryTestFinder(INonThrowingInstructionClassifier quiet) : IEntryTestFinder
{
    private readonly INonThrowingInstructionClassifier _quiet = quiet ?? throw new ArgumentNullException(nameof(quiet));

    public ImmutableArray<int> Find(ControlFlowGraph graph, CilExceptionRegion region)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(region);
        var entry = graph.GetBlockAtOffset(region.TryOffset).Index;
        var tests = new HashSet<int>();
        // A block is looked at again when another that leads to it is found to test.
        var pending = new Queue<int>([entry]);
        while (pending.TryDequeue(out var block))
        {
            if (block != entry && !graph.Predecessors[block].All(tests.Contains) || !Tests(graph, block) || !tests.Add(block)) continue;
            foreach (var next in graph.Successors[block]) pending.Enqueue(next);
        }
        return [.. tests.Order()];
    }

    // What leaves the region or enters another stays with the code around it.
    private bool Tests(ControlFlowGraph graph, int block) =>
        graph.Blocks[block].Instructions.All(instruction => instruction.Operation != CilOperation.Leave && _quiet.Classify(instruction.Operation)) &&
        !graph.Successors[block].Any(graph.ProtectedEntries.Contains);
}
