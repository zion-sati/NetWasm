// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

// From the entry the walk follows only
// instructions nothing else in the program can observe to the first check of a type with an
// initializer on every path. Where every path stops at one BeforeFieldInit type's check, that check runs first
// whichever path the method takes, with nothing observable before it: it moves to the entry, and the walk goes on
// past that type's accesses. It ends at an observable instruction, an exit, an edge back to a block the walk could
// have come from (a loop, which might not end), or paths that stop at different types' checks. One walk over the
// instructions in all, as each resumes where the last stopped.
internal sealed class EntryCheckPlanner(
    IStaticFieldAccessClassifier accesses,
    IStaticFieldOwnerReader owners,
    IPendingInitializationDecider pending,
    IUnobservableInstructionClassifier unobservable,
    ITypeInitializationReader initializations) : IEntryCheckPlanner
{
    private readonly IStaticFieldAccessClassifier _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IStaticFieldOwnerReader _owners = owners ?? throw new ArgumentNullException(nameof(owners));
    private readonly IPendingInitializationDecider _pending = pending ?? throw new ArgumentNullException(nameof(pending));
    private readonly IUnobservableInstructionClassifier _unobservable = unobservable ??
        throw new ArgumentNullException(nameof(unobservable));
    private readonly ITypeInitializationReader _initializations = initializations ??
        throw new ArgumentNullException(nameof(initializations));

    public IReadOnlyList<CilInstruction> Plan(ControlFlowGraph graph, DepthFirstWalk walk, EntryInitializationState state)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(state);
        var hoisted = new List<CilInstruction>();
        var visited = new HashSet<int> { graph.Entry.Index };
        var pending = new Stack<(int Block, int Index)>();
        pending.Push((graph.Entry.Index, 0));
        var stops = new List<(int Block, int Index, StaticFieldOwner Owner)>();
        while (true)
        {
            while (pending.TryPop(out var at))
            {
                var instructions = graph.GetBlock(at.Block).Instructions;
                var index = at.Index;
                for (; index < instructions.Length; index++)
                {
                    var instruction = instructions[index];
                    if (_accesses.Classify(instruction) &&
                        _owners.Read(instruction) is var owner && _pending.IsPending(owner, state))
                    {
                        stops.Add((at.Block, index, owner));
                        break;
                    }
                    if (!_unobservable.Classify(instruction)) return hoisted;
                }
                if (index < instructions.Length) continue;
                foreach (var successor in graph.Successors[at.Block])
                {
                    if (walk.Retreating.Contains((at.Block, successor))) return hoisted;
                    if (visited.Add(successor)) pending.Push((successor, 0));
                }
            }
            if (stops.Count == 0 || _initializations.Read(stops[0].Owner.Type) != TypeInitialization.OnAccess ||
                !stops.All(stop => stops[0].Owner.Initializes(stop.Owner)))
            {
                return hoisted;
            }
            var first = stops[0];
            hoisted.Add(graph.GetBlock(first.Block).Instructions[first.Index]);
            state.Checked.Add(first.Owner.InitializationKey);
            foreach (var stop in stops) pending.Push((stop.Block, stop.Index));
            stops.Clear();
        }
    }
}
