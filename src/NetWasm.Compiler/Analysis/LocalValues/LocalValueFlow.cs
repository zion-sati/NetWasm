// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

// Forward through the blocks until nothing changes. A class only ever splits, so each block changes at most once for each
// local. Nothing is known where a handler starts.
internal sealed class LocalValueFlow(IControlFlowGraphBuilder graphs, IHeldValueRunner runner, IHeldValueJoiner joiner) : ILocalValueFlow
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IHeldValueRunner _runner = runner ?? throw new ArgumentNullException(nameof(runner));
    private readonly IHeldValueJoiner _joiner = joiner ?? throw new ArgumentNullException(nameof(joiner));

    public ImmutableArray<LocalBlock> Find(LocalMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var body = method.Body;
        var graph = _graphs.Build(body);
        var code = graph.Blocks.Select(static block => block.Instructions.RemoveAll(static instruction => instruction.Operation == CilOperation.Nop)).ToArray();
        var handlers = body.ExceptionRegions.SelectMany(static region => new[] { region.HandlerOffset, region.FilterOffset ?? region.HandlerOffset }).ToHashSet();
        ImmutableArray<HeldValue> unknown = [.. Enumerable.Range(0, body.Locals.Length).Select(static local => new HeldValue(local, 0))];
        var entries = new ImmutableArray<HeldValue>?[code.Length];
        var ends = new ImmutableArray<HeldValue>?[code.Length];
        var pending = new SortedSet<int>();
        foreach (var block in graph.Blocks.Where(block => block.Index == 0 || handlers.Contains(block.StartOffset)))
        {
            entries[block.Index] = unknown;
            pending.Add(block.Index);
        }
        while (pending.Count > 0)
        {
            var block = pending.Min;
            pending.Remove(block);
            var end = End(method, code[block], entries[block]!.Value);
            if (ends[block] is { } before && before.SequenceEqual(end)) continue;
            ends[block] = end;
            foreach (var next in graph.Successors[block])
            {
                var known = entries[next];
                if (known is { } same && same.SequenceEqual(end)) continue;
                var entry = known is { } first ? _joiner.Join(first, end) : end;
                if (known is { } held && held.SequenceEqual(entry)) continue;
                entries[next] = entry;
                pending.Add(next);
            }
        }
        return [.. Enumerable.Range(0, code.Length).Where(block => entries[block] is not null)
            .Select(block => new LocalBlock(code[block], entries[block]!.Value))];
    }

    private ImmutableArray<HeldValue> End(LocalMethod method, ImmutableArray<CilInstruction> code, ImmutableArray<HeldValue> entry)
    {
        var held = entry.ToBuilder();
        for (var index = 0; index < code.Length; index++)
        {
            if (code[index] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } })
            {
                held[stored] = _runner.Run(method, code, index, held);
            }
        }
        return held.MoveToImmutable();
    }
}
