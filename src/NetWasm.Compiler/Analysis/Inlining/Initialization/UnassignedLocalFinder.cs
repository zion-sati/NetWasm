// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Initialization;

// A method with .locals init finds every local zero where it is entered (ECMA-335 II.24.4.4). Inlined, its locals are
// its caller's, zeroed at most once on the caller's entry, and not at all when the caller skips initialization: a
// second run in a loop would see the first run's values, as RyuJIT avoids by zeroing an inlinee's locals where it is
// entered. Only the locals the callee may read before it writes them need it: one read, or whose address is taken, on
// some path from its entry before any store. An address taken to initialize the local whole is a store. An exception may
// leave a try block before any of its stores, so its handlers start with what was assigned where the block starts.
internal sealed class UnassignedLocalFinder(IWholeInitializationDecider initializations) : IUnassignedLocalFinder
{
    private readonly IWholeInitializationDecider _initializations =
        initializations ?? throw new ArgumentNullException(nameof(initializations));

    public ImmutableArray<int> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!body.InitializesLocals || body.Locals.IsEmpty || body.Instructions.IsEmpty) return [];
        var instructions = body.Instructions;
        var positions = new Dictionary<int, int>();
        for (var position = 0; position < instructions.Length; position++) positions[instructions[position].Offset] = position;
        var handlers = Handlers(body, positions);
        // The locals assigned on every path to each position; null where no path has arrived yet.
        var assigned = new HashSet<int>?[instructions.Length];
        assigned[0] = [];
        var pending = new Stack<int>([0]);
        var unassigned = new SortedSet<int>();
        while (pending.TryPop(out var start))
        {
            var state = new HashSet<int>(assigned[start]!);
            for (var position = start; position < instructions.Length; position++)
            {
                if (position != start)
                {
                    // Arriving at an instruction others branch to merges with what they brought.
                    if (!Merge(assigned, position, state)) break;
                    state = new HashSet<int>(assigned[position]!);
                }
                var instruction = instructions[position];
                foreach (var handler in handlers[instruction.Offset])
                {
                    if (Merge(assigned, handler, state)) pending.Push(handler);
                }
                switch (instruction)
                {
                    case { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var read } }:
                        if (!state.Contains(read)) unassigned.Add(read);
                        break;
                    case { Operation: CilOperation.LoadLocalAddress, Operand: CilOperand.Index { Value: var reached } }:
                        if (!state.Contains(reached) && !_initializations.InitializesWhole(body, position, reached)) unassigned.Add(reached);
                        state.Add(reached);
                        break;
                    case { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } }:
                        state.Add(stored);
                        break;
                }
                if (instruction.Operand is CilOperand.BranchTarget target && positions.TryGetValue(target.Offset, out var taken) &&
                    Merge(assigned, taken, state))
                {
                    pending.Push(taken);
                }
                if (instruction.Operation is CilOperation.Branch or CilOperation.Return or CilOperation.Throw or
                    CilOperation.Rethrow or CilOperation.Leave or CilOperation.EndFinally or CilOperation.EndFilter)
                {
                    break;
                }
            }
        }
        return [.. unassigned];
    }

    // Where the handlers and filters of the try blocks that start at each offset start.
    private static ILookup<int, int> Handlers(CilMethodBody body, Dictionary<int, int> positions) => body.ExceptionRegions
        .SelectMany(region => (IEnumerable<(int Try, int Entry)>)(region.FilterOffset is { } filter
            ? [(region.TryOffset, positions[region.HandlerOffset]), (region.TryOffset, positions[filter])]
            : [(region.TryOffset, positions[region.HandlerOffset])]))
        .ToLookup(static entry => entry.Try, static entry => entry.Entry);

    // Narrows what position has on arrival to what state also brings; whether it changed or arrived first.
    private static bool Merge(HashSet<int>?[] assigned, int position, HashSet<int> state)
    {
        if (assigned[position] is not { } existing)
        {
            assigned[position] = new HashSet<int>(state);
            return true;
        }
        var before = existing.Count;
        existing.IntersectWith(state);
        return existing.Count != before;
    }
}
