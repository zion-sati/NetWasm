// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// Each protected part but one gets a copy of the handler, so the copies may be no longer than `growth` instructions.
internal sealed class RegionEntrySplitPlanner(IEntryTestFinder tests, IRegionPartFinder parts, ITypedStackValidator stacks, int growth) : IRegionEntrySplitPlanner
{
    private readonly IEntryTestFinder _tests = tests ?? throw new ArgumentNullException(nameof(tests));
    private readonly IRegionPartFinder _parts = parts ?? throw new ArgumentNullException(nameof(parts));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));

    public IEnumerable<RegionSplit> Plan(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var starts = graph.MethodBody.ExceptionRegions.CountBy(static region => region.TryOffset).ToDictionary();
        StackDictionary? entryStacks = null;
        foreach (var region in graph.ReachableRegions.Where(region => region.Kind == CilExceptionRegionKind.Fault && starts[region.TryOffset] == 1)
            .OrderBy(static region => region.TryLength))
        {
            if (Split(graph, region) is not { } split) continue;
            // A leave into a part takes nothing on the stack with it.
            entryStacks ??= _stacks.Validate(graph).EntryStacks;
            if (split.Parts.All(part => entryStacks[part.Entry].IsEmpty)) yield return split;
        }
    }

    private RegionSplit? Split(ControlFlowGraph graph, CilExceptionRegion region)
    {
        var first = graph.GetBlockAtOffset(region.TryOffset).Index;
        var blocks = graph.Blocks.Skip(first).TakeWhile(block => block.StartOffset < region.TryOffset + region.TryLength)
            .Select(static block => block.Index).ToHashSet();
        var tests = _tests.Find(graph, region);
        blocks.ExceptWith(tests);
        if (tests.SelectMany(block => graph.Successors[block]).Where(blocks.Contains).Distinct().Count() < 2) return null;

        ImmutableArray<RegionPart> parts = [new(first, tests, IsProtected: false), .. _parts.Find(graph, blocks)];
        var partOf = parts.SelectMany(static (part, index) => part.Blocks.Select(block => (block, index)))
            .ToDictionary(static pair => pair.block, static pair => pair.index);
        // Code nothing reaches is in no part, and a region inside this one may end in it.
        return blocks.All(partOf.ContainsKey) && CopiesFit(graph, region, parts) && KeepsProtectedEntries(graph, blocks, partOf)
            ? new(graph, region, parts, partOf)
            : null;
    }

    private bool CopiesFit(ControlFlowGraph graph, CilExceptionRegion region, ImmutableArray<RegionPart> parts)
    {
        var handler = graph.Blocks.Skip(graph.GetBlockAtOffset(region.HandlerOffset).Index)
            .TakeWhile(block => block.StartOffset < region.HandlerOffset + region.HandlerLength).Sum(static block => block.Instructions.Length);
        return (long)handler * (parts.Count(static part => part.IsProtected) - 1) <= growth;
    }

    // A protected block is entered from the block before it, which stays there.
    private static bool KeepsProtectedEntries(ControlFlowGraph graph, HashSet<int> blocks, Dictionary<int, int> partOf) =>
        blocks.Where(graph.ProtectedEntries.Contains).All(block => partOf[block] == partOf[block - 1]);
}
