// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// A block belongs with the one that dominates it immediately. The dominators follow exceptions too, so the handler of a
// protected block among the blocks goes with it.
internal sealed class RegionPartFinder(IExceptionalDominanceAnalyzer dominance, INonThrowingInstructionClassifier quiet) : IRegionPartFinder
{
    private readonly IExceptionalDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly INonThrowingInstructionClassifier _quiet = quiet ?? throw new ArgumentNullException(nameof(quiet));

    public ImmutableArray<RegionPart> Find(ControlFlowGraph graph, IReadOnlySet<int> blocks)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(blocks);
        var dominators = _dominance.Analyze(graph);
        var entryOf = new Dictionary<int, int>();
        foreach (var block in blocks.Where(dominators.Contains)) SetEntry(dominators, blocks, entryOf, block);
        return
        [
            .. entryOf.GroupBy(static pair => pair.Value, static pair => pair.Key).OrderBy(static part => part.Key)
                .Select(part => new RegionPart(part.Key, [.. part.Order()], part.Any(block => CanThrow(graph, block)))),
        ];
    }

    // Goes up from the block to one whose part is known, or that no other of the blocks dominates.
    private static void SetEntry(DominatorTree dominators, IReadOnlySet<int> blocks, Dictionary<int, int> entryOf, int block)
    {
        var passed = new Stack<int>([block]);
        while (!entryOf.ContainsKey(passed.Peek()) && dominators.ImmediateDominator(passed.Peek()) is { } above && blocks.Contains(above)) passed.Push(above);
        var entry = entryOf.GetValueOrDefault(passed.Peek(), passed.Peek());
        foreach (var below in passed) entryOf[below] = entry;
    }

    private bool CanThrow(ControlFlowGraph graph, int block) =>
        graph.Blocks[block].Instructions.Any(instruction => !_quiet.Classify(instruction.Operation));
}
