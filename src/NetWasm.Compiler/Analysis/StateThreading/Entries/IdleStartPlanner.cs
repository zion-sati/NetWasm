// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// An iterator gets the enumerator it loops over inside the block whose handler disposes it. The handler tests for one first,
// so the code up to the store that says there is one needs no handler.
// Moved out where it may box the enumerator, it leaves the loop to be split from the one an empty collection takes.
internal sealed class IdleStartPlanner(
    ITypedStackValidator stacks,
    IReadOnlyList<IIdleHandlerReader> handlers,
    INonThrowingInstructionClassifier quiet,
    IReplaceableObjectTypeReader objects) : IIdleStartPlanner
{
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IReadOnlyList<IIdleHandlerReader> _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
    private readonly INonThrowingInstructionClassifier _quiet = quiet ?? throw new ArgumentNullException(nameof(quiet));
    private readonly IReplaceableObjectTypeReader _objects = objects ?? throw new ArgumentNullException(nameof(objects));

    public RegionSplit? Plan(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        return graph.ReachableRegions.Where(static region => region.Kind is CilExceptionRegionKind.Fault or CilExceptionRegionKind.Finally)
            .SelectMany(region => _handlers.Select(reader => reader.Read(graph, region) is { } handler ? Split(graph, region, handler) : null)).OfType<RegionSplit>()
            // A protected block is entered with nothing on the stack.
            .FirstOrDefault(split => _stacks.Validate(graph).EntryStacks[split.Parts[1].Entry].IsEmpty);
    }

    private RegionSplit? Split(ControlFlowGraph graph, CilExceptionRegion region, IdleHandler handler)
    {
        var entry = graph.GetBlockAtOffset(region.TryOffset).Index;
        if (!IsIdleBefore(graph, entry, handler)) return null;
        var blocks = Within(graph, region.TryOffset, region.TryLength).ToHashSet();
        if (Start(graph, blocks, entry, handler) is not { } start || !MakesObject(graph, start) ||
            handler.Clears && start.Any(block => !graph.Successors[block].All(blocks.Contains))) return null;
        blocks.ExceptWith(start);
        int[] next = [.. start.SelectMany(block => graph.Successors[block]).Where(blocks.Contains).Distinct()];
        return next is [var rest] && !blocks.SelectMany(block => graph.Successors[block]).Any(start.Contains) && IsApart(graph, region, start)
            ? new(graph, region, [new(entry, [.. start.Order()], IsProtected: false), new(rest, [.. blocks.Order()], IsProtected: true)],
                start.Select(static block => (block, Part: 0)).Concat(blocks.Select(static block => (block, Part: 1)))
                    .ToDictionary(static pair => pair.block, static pair => pair.Part))
            : null;
    }

    // One that makes none leaves nothing to know in the loop, which then needs no second copy.
    private bool MakesObject(ControlFlowGraph graph, HashSet<int> start) =>
        start.Any(block => graph.Blocks[block].Instructions.Any(instruction => _objects.Read(instruction) is not null));

    // The code right before the region, the only way in, stores it.
    private static bool IsIdleBefore(ControlFlowGraph graph, int entry, IdleHandler handler)
    {
        if (graph.SolePredecessor(entry) is not { } before || before != entry - 1) return false;
        return graph.Blocks[before].Instructions.LastOrDefault(instruction => Stores(instruction, handler.Local)) is { } store &&
            handler.IdleStores.Contains(store.Offset);
    }

    // The blocks that run while the handler does nothing, with those that end that by a store last, or null where the handler may run after
    // such a store: the block throws, or leaves the region, which runs a finally.
    private HashSet<int>? Start(ControlFlowGraph graph, HashSet<int> blocks, int entry, IdleHandler handler)
    {
        var start = new HashSet<int> { entry };
        var pending = new Stack<int>(start);
        while (pending.TryPop(out var block))
        {
            var code = graph.Blocks[block].Instructions;
            var store = Enumerable.Range(0, code.Length).FirstOrDefault(index =>
                Stores(code[index], handler.Local) && !handler.IdleStores.Contains(code[index].Offset), code.Length);
            if (store < code.Length)
            {
                if (!code.Skip(store + 1).All(instruction => _quiet.Classify(instruction.Operation)) ||
                    !graph.Successors[block].All(blocks.Contains)) return null;
                continue;
            }
            foreach (var next in graph.Successors[block].Where(blocks.Contains).Where(start.Add)) pending.Push(next);
        }
        return start;
    }

    // A block protected inside this one stays whole, and is entered from the block before it.
    private static bool IsApart(ControlFlowGraph graph, CilExceptionRegion region, HashSet<int> start) =>
        graph.MethodBody.ExceptionRegions.Where(inner => !ReferenceEquals(inner, region) && Holds(region, inner.TryOffset) && inner.TryLength < region.TryLength)
            .All(inner => !start.Contains(graph.GetBlockAtOffset(inner.TryOffset).Index - 1) &&
                !Within(graph, inner.TryOffset, inner.TryLength).Any(start.Contains));

    private static IEnumerable<int> Within(ControlFlowGraph graph, int offset, int length) =>
        graph.Blocks.Skip(graph.GetBlockAtOffset(offset).Index).TakeWhile(block => block.StartOffset < offset + length).Select(static block => block.Index);

    private static bool Holds(CilExceptionRegion region, int offset) => offset >= region.TryOffset && offset < region.TryOffset + region.TryLength;

    private static bool Stores(CilInstruction instruction, int local) => instruction.Operation == CilOperation.StoreLocal &&
        ((CilOperand.Index)instruction.Operand).Value == local;
}
