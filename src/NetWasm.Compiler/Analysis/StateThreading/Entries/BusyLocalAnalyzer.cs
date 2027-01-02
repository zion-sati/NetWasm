// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// Goes forward from the method's start and from its handlers, where each of them may, and joins what comes from every side.
internal sealed class BusyLocalAnalyzer : IBusyLocalAnalyzer
{
    public IReadOnlyDictionary<int, IReadOnlySet<int>> Analyze(ControlFlowGraph graph, IdleHandler handler)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var busy = new Dictionary<int, IReadOnlySet<int>>();
        var pending = new Queue<int>();
        foreach (var start in graph.HandlerEntries.Add(graph.Entry.Index)) Enter(start, handler.Locals);
        while (pending.TryDequeue(out var block))
        {
            var after = After(graph.Blocks[block], busy[block], handler);
            foreach (var next in graph.Successors[block]) Enter(next, after);
        }
        return busy;

        void Enter(int block, IReadOnlySet<int> locals)
        {
            if (busy.TryGetValue(block, out var known) && locals.All(known.Contains)) return;
            busy[block] = known is null ? locals : locals.Union(known).ToHashSet();
            pending.Enqueue(block);
        }
    }

    private static HashSet<int> After(BasicBlock block, IReadOnlySet<int> before, IdleHandler handler)
    {
        var busy = before.ToHashSet();
        foreach (var instruction in block.Instructions)
        {
            if (instruction is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } || !handler.Locals.Contains(local)) continue;
            if (handler.IdleStores.Contains(instruction.Offset)) busy.Remove(local);
            else busy.Add(local);
        }
        return busy;
    }
}
