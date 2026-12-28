// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// An iterator gets the enumerator it loops over inside the block whose handler disposes it. The handler tests the local for
// null first, which it holds until then, so the code up to that store needs no handler.
// Moved out where it may box the enumerator, it leaves the loop to be split from the one an empty collection takes.
internal sealed class IdleStartPlanner(
    ITypedStackValidator stacks,
    INonThrowingInstructionClassifier quiet,
    IReplaceableObjectTypeReader objects) : IIdleStartPlanner
{
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly INonThrowingInstructionClassifier _quiet = quiet ?? throw new ArgumentNullException(nameof(quiet));
    private readonly IReplaceableObjectTypeReader _objects = objects ?? throw new ArgumentNullException(nameof(objects));

    public RegionSplit? Plan(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        return graph.ReachableRegions.Where(static region => region.Kind is CilExceptionRegionKind.Fault or CilExceptionRegionKind.Finally)
            .Select(region => Split(graph, region)).OfType<RegionSplit>()
            // A protected block is entered with nothing on the stack.
            .FirstOrDefault(split => _stacks.Validate(graph).EntryStacks[split.Parts[1].Entry].IsEmpty);
    }

    private RegionSplit? Split(ControlFlowGraph graph, CilExceptionRegion region)
    {
        var entry = graph.GetBlockAtOffset(region.TryOffset).Index;
        if (Disposed(graph, region) is not var (local, clears) || !IsNullBefore(graph, entry, local)) return null;
        var blocks = Within(graph, region.TryOffset, region.TryLength).ToHashSet();
        if (Start(graph, blocks, entry, local) is not { } start || !MakesObject(graph, start) || clears && start.Any(block => !graph.Successors[block].All(blocks.Contains))) return null;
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

    // The local whose null makes the handler do nothing, or only clear locals nothing outside the region reads. The region
    // itself could read those if the method caught the exception and came back.
    private static (int Local, bool Clears)? Disposed(ControlFlowGraph graph, CilExceptionRegion region)
    {
        var handler = Within(graph, region.HandlerOffset, region.HandlerLength).SelectMany(block => graph.Blocks[block].Instructions)
            .Where(static instruction => instruction.Operation != CilOperation.Nop).ToArray();
        return handler is [{ Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } },
        { Operation: CilOperation.BranchIfFalse, Operand: CilOperand.BranchTarget { Offset: var target } }, ..] &&
            Cleared([.. handler.SkipWhile(instruction => instruction.Offset < target)]) is { } cleared &&
            !graph.MethodBody.Instructions.Any(instruction => instruction.Operation == CilOperation.LoadLocalAddress && IsOf(instruction, local)) &&
            !ReadsOutside(graph.MethodBody, region, cleared) &&
            (cleared.Count == 0 || !graph.MethodBody.ExceptionRegions.Any(outer =>
                outer.Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter && Holds(outer, region.TryOffset)))
                ? (local, cleared.Count != 0)
                : null;
    }

    // The locals code clears that does only that before the handler ends, or null.
    private static HashSet<int>? Cleared(CilInstruction[] code)
    {
        var cleared = new HashSet<int>();
        var index = 0;
        while (index + 1 < code.Length && Cleared(code[index], code[index + 1]) is { } local)
        {
            cleared.Add(local);
            index += 2;
        }
        return index < code.Length && code[index].Operation == CilOperation.EndFinally ? cleared : null;
    }

    private static int? Cleared(CilInstruction first, CilInstruction second) => (first.Operation, second.Operation) switch
    {
        (CilOperation.LoadLocalAddress, CilOperation.InitializeObject) => ((CilOperand.Index)first.Operand).Value,
        (CilOperation.LoadNull or CilOperation.LoadInt32, CilOperation.StoreLocal) => ((CilOperand.Index)second.Operand).Value,
        _ => null,
    };

    private static bool ReadsOutside(CilMethodBody body, CilExceptionRegion region, HashSet<int> locals) =>
        body.Instructions.Where((instruction, index) => instruction.Operation == CilOperation.LoadLocal ||
                instruction.Operation == CilOperation.LoadLocalAddress && body.Instructions[index + 1].Operation != CilOperation.InitializeObject)
            .Any(instruction => locals.Contains(((CilOperand.Index)instruction.Operand).Value) && !IsIn(region, instruction.Offset));

    private static bool IsIn(CilExceptionRegion region, int offset) => Holds(region, offset) ||
        offset >= region.HandlerOffset && offset < region.HandlerOffset + region.HandlerLength;

    // The code right before the region, the only way in, stores it.
    private static bool IsNullBefore(ControlFlowGraph graph, int entry, int local)
    {
        if (graph.SolePredecessor(entry) is not { } before || before != entry - 1) return false;
        var code = graph.Blocks[before].Instructions;
        var store = code.Length - 1;
        while (store >= 0 && !Stores(code[store], local)) store--;
        return store > 0 && code[store - 1].Operation == CilOperation.LoadNull;
    }

    // The blocks that run while the local is null, with those that store it last, or null where the handler may run after
    // such a store: the block throws, or leaves the region, which runs a finally.
    private HashSet<int>? Start(ControlFlowGraph graph, HashSet<int> blocks, int entry, int local)
    {
        var start = new HashSet<int> { entry };
        var pending = new Stack<int>(start);
        while (pending.TryPop(out var block))
        {
            var code = graph.Blocks[block].Instructions;
            var store = Enumerable.Range(0, code.Length).FirstOrDefault(index =>
                Stores(code[index], local) && (index == 0 || code[index - 1].Operation != CilOperation.LoadNull), code.Length);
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

    private static bool Stores(CilInstruction instruction, int local) => instruction.Operation == CilOperation.StoreLocal && IsOf(instruction, local);

    private static bool IsOf(CilInstruction instruction, int local) => ((CilOperand.Index)instruction.Operand).Value == local;
}
