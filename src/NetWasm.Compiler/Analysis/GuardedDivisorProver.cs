// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

using Slot = (bool Argument, int Index);

/// <summary>Proves the divisors a branch on their argument or local has already found non-zero.</summary>
internal interface IGuardedDivisorProver
{
    // The offsets, among the checks', whose divisor cannot be zero.
    ImmutableHashSet<int> Prove(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> checks);
}

// A division whose divisor an argument or local pushes just before it, as `x != 0 && y / x` and `if (n != 0) t / n` are
// compiled, divides by what the slot holds there. A brtrue or brfalse on that slot, ending a block whose non-zero edge
// is the only way into the block it reaches, finds the slot non-zero in every block that block dominates, as long as
// none of those blocks stores to the slot and nothing takes its address: from the last time control took that edge,
// every block on the way to the division is one it dominates. A handler or filter is not on those paths, as control
// enters it from wherever its protected block throws or leaves (a finally runs between a leave and its target), so a
// store inside one rules its slot out too. Ranges cannot say this, as zero lies inside an unsigned
// or native integer's range. One walk of the dominator tree numbers its blocks, so whether a test's blocks store to its
// slot is a search of that slot's sorted stores; a second walk keeps count of the tests on the path. The work is
// O(n log n) in the body.
internal sealed class GuardedDivisorProver(IControlFlowDominanceAnalyzer dominance) : IGuardedDivisorProver
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));

    public ImmutableHashSet<int> Prove(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> checks)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(checks);
        var graph = controlFlow.Graph;
        var tree = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        var children = new Dictionary<int, List<int>>();
        var roots = new List<int>();
        foreach (var block in graph.ReachableBlocks.Order())
        {
            if (tree.ImmediateDominator(block) is int parent)
            {
                if (!children.TryGetValue(parent, out var list)) children[parent] = list = [];
                list.Add(block);
            }
            else
            {
                roots.Add(block);
            }
        }
        var (enter, exit) = Number(roots, children);
        var tests = Tests(graph, tree, enter, exit, Stores(graph, enter));
        if (tests.Count == 0) return [];
        var proven = ImmutableHashSet.CreateBuilder<int>();
        var active = new Dictionary<Slot, int>();
        // Entering a block counts its test; leaving it, after its subtree, uncounts it.
        var walk = new Stack<(int Block, bool Leaving)>();
        foreach (var root in roots)
        {
            walk.Push((root, false));
            while (walk.TryPop(out var step))
            {
                var tested = tests.TryGetValue(step.Block, out var slot);
                if (step.Leaving)
                {
                    if (tested) active[slot]--;
                    continue;
                }
                if (tested) active[slot] = active.GetValueOrDefault(slot) + 1;
                var instructions = graph.Blocks[step.Block].Instructions;
                for (var index = 1; index < instructions.Length; index++)
                {
                    if (checks.Contains(instructions[index].Offset) && Loaded(instructions[index - 1]) is { } divisor &&
                        active.GetValueOrDefault(divisor) > 0)
                    {
                        proven.Add(instructions[index].Offset);
                    }
                }
                walk.Push((step.Block, true));
                if (children.TryGetValue(step.Block, out var next))
                {
                    foreach (var child in next) walk.Push((child, false));
                }
            }
        }
        return proven.ToImmutable();
    }

    // Each block's place in a preorder walk of the dominator tree, and the last place in its subtree: a block dominates
    // exactly the blocks numbered from its own place to its last.
    private static (Dictionary<int, int> Enter, Dictionary<int, int> Exit) Number(List<int> roots, Dictionary<int, List<int>> children)
    {
        var enter = new Dictionary<int, int>();
        var exit = new Dictionary<int, int>();
        var walk = new Stack<(int Block, bool Leaving)>();
        foreach (var root in roots)
        {
            walk.Push((root, false));
            while (walk.TryPop(out var step))
            {
                if (step.Leaving)
                {
                    exit[step.Block] = enter.Count - 1;
                    continue;
                }
                enter[step.Block] = enter.Count;
                walk.Push((step.Block, true));
                if (children.TryGetValue(step.Block, out var next))
                {
                    foreach (var child in next) walk.Push((child, false));
                }
            }
        }
        return (enter, exit);
    }

    // Where each slot is stored, as the sorted places of the blocks that store it; null for a slot whose address the body
    // takes or that a handler or filter stores. A slot never stored is absent.
    private static Dictionary<Slot, List<int>?> Stores(ControlFlowGraph graph, Dictionary<int, int> enter)
    {
        var handlers = HandlerBlocks(graph);
        var stores = new Dictionary<Slot, List<int>?>();
        foreach (var (block, place) in enter)
        {
            foreach (var instruction in graph.Blocks[block].Instructions)
            {
                switch (instruction.Operation)
                {
                    case CilOperation.LoadArgumentAddress:
                    case CilOperation.LoadLocalAddress:
                        stores[(instruction.Operation == CilOperation.LoadArgumentAddress, Index(instruction))] = null;
                        break;
                    case CilOperation.StoreArgument:
                    case CilOperation.StoreLocal:
                        Slot slot = (instruction.Operation == CilOperation.StoreArgument, Index(instruction));
                        if (handlers.Contains(block))
                        {
                            stores[slot] = null;
                            break;
                        }
                        if (!stores.TryGetValue(slot, out var places)) stores[slot] = places = [];
                        places?.Add(place);
                        break;
                }
            }
        }
        foreach (var places in stores.Values) places?.Sort();
        return stores;
    }

    // The blocks inside a handler or a filter. Each range marks the blocks it starts and ends at in offset order, and one
    // sweep adds the marks up, so nested ranges cost no more than their ends.
    private static HashSet<int> HandlerBlocks(ControlFlowGraph graph)
    {
        var handlers = new HashSet<int>();
        var regions = graph.MethodBody.ExceptionRegions;
        if (regions.IsEmpty) return handlers;
        var starts = new int[graph.Blocks.Length];
        var blocks = new int[graph.Blocks.Length];
        for (var index = 0; index < starts.Length; index++) (starts[index], blocks[index]) = (graph.Blocks[index].StartOffset, graph.Blocks[index].Index);
        Array.Sort(starts, blocks);
        var marks = new int[starts.Length + 1];
        foreach (var region in regions)
        {
            Mark(region.HandlerOffset, region.HandlerOffset + region.HandlerLength);
            if (region.FilterOffset is int filter) Mark(filter, region.HandlerOffset);
        }
        var depth = 0;
        for (var index = 0; index < starts.Length; index++)
        {
            depth += marks[index];
            if (depth > 0) handlers.Add(blocks[index]);
        }
        return handlers;

        void Mark(int start, int end)
        {
            marks[Position(start)]++;
            marks[Position(end)]--;
        }

        int Position(int offset)
        {
            var index = Array.BinarySearch(starts, offset);
            return index < 0 ? ~index : index;
        }
    }

    // The blocks whose only way in is a test's non-zero edge, by the slot the test found non-zero, where none of the
    // blocks they dominate stores to that slot.
    private static Dictionary<int, Slot> Tests(ControlFlowGraph graph, DominatorTree tree, Dictionary<int, int> enter,
        Dictionary<int, int> exit, Dictionary<Slot, List<int>?> stores)
    {
        var tests = new Dictionary<int, Slot>();
        foreach (var block in enter.Keys)
        {
            var instructions = graph.Blocks[block].Instructions;
            if (instructions.Length < 2 || instructions[^1].Operation is not (CilOperation.BranchIfTrue or CilOperation.BranchIfFalse) ||
                Loaded(instructions[^2]) is not { } slot)
            {
                continue;
            }
            var (taken, notTaken) = graph.GetConditionalTargets(block);
            var nonZero = instructions[^1].Operation == CilOperation.BranchIfTrue ? taken : notTaken;
            if (taken == notTaken || graph.Predecessors[nonZero] is not [var only] || only != block ||
                tree.ImmediateDominator(nonZero) != block)
            {
                continue;
            }
            if (stores.TryGetValue(slot, out var places) &&
                (places is null || StoresWithin(places, enter[nonZero], exit[nonZero])))
            {
                continue;
            }
            tests[nonZero] = slot;
        }
        return tests;
    }

    // Whether a sorted list of places holds one from first to last.
    private static bool StoresWithin(List<int> places, int first, int last)
    {
        var index = places.BinarySearch(first);
        if (index < 0) index = ~index;
        return index < places.Count && places[index] <= last;
    }

    private static Slot? Loaded(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.LoadArgument => (true, Index(instruction)),
        CilOperation.LoadLocal => (false, Index(instruction)),
        _ => null,
    };

    private static int Index(CilInstruction instruction) => ((CilOperand.Index)instruction.Operand).Value;
}
