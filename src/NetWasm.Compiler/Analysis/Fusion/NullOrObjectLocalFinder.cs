// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Each load comes after a store that ran since the object was made, so the object it may find is that one, not one an earlier
// iteration made. So it is too where the local never holds an object when the next is made, as in a handler, which an exception
// may enter before the object is made. A load that no null test takes must find the object: only stores of it reach the load, or its block is
// entered from a test that found one. A filter that stores the local and then answers false leaves its store to whichever handler
// takes the exception, for which the graph has no edge, so a local a filter stores is left alone.
internal sealed class NullOrObjectLocalFinder(
    INullOrObjectLocalReader locals,
    IControlFlowGraphBuilder graphs,
    IControlFlowDominanceAnalyzer dominance,
    IStoreReachDecider reach,
    IReachingStores reaching,
    IMadeWhileHeldDecider madeWhileHeld) : INullOrObjectLocalFinder
{
    private readonly INullOrObjectLocalReader _locals = locals ?? throw new ArgumentNullException(nameof(locals));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly IStoreReachDecider _reach = reach ?? throw new ArgumentNullException(nameof(reach));
    private readonly IReachingStores _reaching = reaching ?? throw new ArgumentNullException(nameof(reaching));
    private readonly IMadeWhileHeldDecider _madeWhileHeld = madeWhileHeld ?? throw new ArgumentNullException(nameof(madeWhileHeld));

    public ImmutableArray<NullOrObjectLocal> Find(CilMethodBody body)
    {
        var candidates = _locals.Read(body);
        if (candidates.IsEmpty) return [];
        var instructions = body.Instructions;
        var graph = _graphs.Build(body);
        if (_reaching.Resolve(graph, candidates.Select(static candidate => candidate.Local).ToHashSet()) is not { } arriving) return [];
        var blocks = graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index))
            .SelectMany(static block => block.Instructions.Select(instruction => (instruction.Offset, block.Index)))
            .ToDictionary(static pair => pair.Offset, static pair => pair.Index);
        var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        return [.. candidates.Where(Holds)];

        bool Reaches(int store, int load) => blocks.ContainsKey(instructions[store].Offset) && blocks.ContainsKey(instructions[load].Offset) &&
            _reach.Reaches(body, blocks, dominators, store, load);

        bool Holds(NullOrObjectLocal local)
        {
            var since = local.NullStores.Concat(local.ObjectStores).Where(store => Reaches(local.Made, store)).ToArray();
            var objects = local.ObjectStores.Select(store => instructions[store].Offset).ToHashSet();
            return local.ObjectStores.All(since.Contains) && !local.NullStores.Concat(local.ObjectStores).Any(IsInFilter) &&
                (local.Tests.Concat(local.Objects).All(load => since.Any(store => Reaches(store, load))) ||
                    local.Tests.Concat(local.Objects).All(IsStored) && !_madeWhileHeld.IsMadeWhileHeld(graph, local)) &&
                local.Objects.All(load => arriving[instructions[load].Offset].All(objects.Contains) || Tested(local, load));
        }

        bool IsInFilter(int store) => body.ExceptionRegions.Any(region => region.FilterOffset is { } filter &&
            filter <= instructions[store].Offset && instructions[store].Offset < region.HandlerOffset);

        // Whether the load finds what a store left there, not what the local holds when the method starts.
        bool IsStored(int load) => arriving[instructions[load].Offset] is { IsEmpty: false } stores && !stores.Contains(ReachingStores.Entry);

        // Whether the only way into the load's block is a test that found the object, with no store of the local since.
        bool Tested(NullOrObjectLocal local, int load)
        {
            var block = graph.Blocks[blocks[instructions[load].Offset]];
            if (graph.SolePredecessor(block.Index) is not { } before) return false;
            var test = graph.Blocks[before].Terminator;
            if (!local.Tests.Any(tested => instructions[tested].NextOffset == test.Offset) ||
                local.NullStores.Any(store => block.StartOffset <= instructions[store].Offset && store < load))
            {
                return false;
            }
            var target = ((CilOperand.BranchTarget)test.Operand).Offset;
            return target != test.NextOffset && (block.StartOffset == target) == (test.Operation == CilOperation.BranchIfTrue);
        }
    }
}
