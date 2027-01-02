// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System;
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
    IBusyLocalAnalyzer busy,
    INonThrowingInstructionClassifier quiet,
    IReplaceableObjectTypeReader objects) : IIdleStartPlanner
{
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IReadOnlyList<IIdleHandlerReader> _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));
    private readonly IBusyLocalAnalyzer _busy = busy ?? throw new ArgumentNullException(nameof(busy));
    private readonly INonThrowingInstructionClassifier _quiet = quiet ?? throw new ArgumentNullException(nameof(quiet));
    private readonly IReplaceableObjectTypeReader _objects = objects ?? throw new ArgumentNullException(nameof(objects));

    public RegionSplit? Plan(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        return graph.ReachableRegions.Where(static region => region.Kind is CilExceptionRegionKind.Fault or CilExceptionRegionKind.Finally)
            // What follows looks through the whole method for each region, and most regions of a long one make no object.
            .Where(region => MakesObject(graph, Within(graph, region.TryOffset, region.TryLength)))
            .SelectMany(region => _handlers.Select(reader => reader.Read(graph, region) is { } handler ? Split(graph, region, handler) : null)).OfType<RegionSplit>()
            // A protected block is entered with nothing on the stack.
            .FirstOrDefault(split => Crossings(split).All(block => _stacks.Validate(graph).EntryStacks[block].IsEmpty));
    }

    private static IEnumerable<int> Crossings(RegionSplit split) => split.PartOf.Keys
        .SelectMany(block => split.Graph.Successors[block].Where(next => split.PartOf.TryGetValue(next, out var part) && part != split.PartOf[block]));

    private RegionSplit? Split(ControlFlowGraph graph, CilExceptionRegion region, IdleHandler handler)
    {
        var entry = graph.GetBlockAtOffset(region.TryOffset).Index;
        if (StoresInHandler(graph, handler)) return null;
        var busy = _busy.Analyze(graph, handler);
        if (busy[entry].Count != 0) return null;
        var blocks = Within(graph, region.TryOffset, region.TryLength).ToHashSet();
        var idle = Leading(graph, entry, blocks.Where(block => busy.TryGetValue(block, out var locals) && locals.Count == 0).ToHashSet());
        if (!MakesObject(graph, idle) || !idle.All(block => StaysIdle(graph, blocks, block, handler))) return null;
        blocks.ExceptWith(idle);
        int[] next = [.. idle.SelectMany(block => graph.Successors[block]).Where(blocks.Contains).Distinct()];
        var back = blocks.SelectMany(block => graph.Successors[block]).Where(idle.Contains).ToHashSet();
        return next is [var rest] && (back.Count == 0 || !handler.Clears) && IsApart(graph, region, idle)
            ? new(graph, region, [new(entry, [.. idle.Order()], IsProtected: false), new(rest, [.. blocks.Order()], IsProtected: true)],
                idle.Select(static block => (block, Part: 0)).Concat(blocks.Select(static block => (block, Part: 1)))
                    .ToDictionary(static pair => pair.block, static pair => pair.Part))
            : null;
    }

    // The idle blocks the region starts with. Idle code after the loop stays in the region: out of it, it is
    // a place to go on at after the region, and the method's loops then keep more values at a time.
    private static HashSet<int> Leading(ControlFlowGraph graph, int entry, HashSet<int> idle)
    {
        var leading = new HashSet<int> { entry };
        var pending = new Queue<int>(leading);
        while (pending.TryDequeue(out var block))
        {
            foreach (var next in graph.Successors[block].Where(idle.Contains).Where(leading.Add)) pending.Enqueue(next);
        }
        return leading;
    }

    private static bool StoresInHandler(ControlFlowGraph graph, IdleHandler handler) =>
        graph.MethodBody.Instructions.Any(instruction => Stores(instruction, handler.Locals) && !handler.IdleStores.Contains(instruction.Offset) &&
            graph.MethodBody.ExceptionRegions.Any(region => instruction.Offset >= (region.FilterOffset ?? region.HandlerOffset) &&
                instruction.Offset < region.HandlerOffset + region.HandlerLength));

    // Where the block gives the handler something to do it does that last, and goes on inside the region.
    private bool StaysIdle(ControlFlowGraph graph, HashSet<int> blocks, int block, IdleHandler handler)
    {
        var code = graph.Blocks[block].Instructions;
        var store = Enumerable.Range(0, code.Length).FirstOrDefault(index =>
            Stores(code[index], handler.Locals) && !handler.IdleStores.Contains(code[index].Offset), code.Length);
        return store == code.Length
            ? !handler.Clears || graph.Successors[block].All(blocks.Contains)
            : code.Skip(store + 1).All(instruction => _quiet.Classify(instruction.Operation)) && graph.Successors[block].All(blocks.Contains);
    }

    // One that makes none leaves nothing to know in the loop, which then needs no second copy.
    private bool MakesObject(ControlFlowGraph graph, IEnumerable<int> start) =>
        start.Any(block => graph.Blocks[block].Instructions.Any(instruction => _objects.Read(instruction) is not null));

    // A block protected inside this one stays whole, and is entered from the block before it.
    private static bool IsApart(ControlFlowGraph graph, CilExceptionRegion region, HashSet<int> start) =>
        graph.MethodBody.ExceptionRegions.Where(inner => !ReferenceEquals(inner, region) && Holds(region, inner.TryOffset) && inner.TryLength < region.TryLength)
            .All(inner => !start.Contains(graph.GetBlockAtOffset(inner.TryOffset).Index - 1) &&
                !Within(graph, inner.TryOffset, inner.TryLength).Any(start.Contains));

    private static IEnumerable<int> Within(ControlFlowGraph graph, int offset, int length) =>
        graph.Blocks.Skip(graph.GetBlockAtOffset(offset).Index).TakeWhile(block => block.StartOffset < offset + length).Select(static block => block.Index);

    private static bool Holds(CilExceptionRegion region, int offset) => offset >= region.TryOffset && offset < region.TryOffset + region.TryLength;

    private static bool Stores(CilInstruction instruction, ImmutableHashSet<int> locals) => instruction.Operation == CilOperation.StoreLocal &&
        locals.Contains(((CilOperand.Index)instruction.Operand).Value);
}
