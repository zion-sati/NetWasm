// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

// A block ending in a branch on (uint)index < (uint)array.Length, or its reverse, with the index and the array read from
// locals or arguments, bounds the index by the array's length along the edge where that holds: blt.un and bgt.un (length
// first) when taken, bge.un and ble.un (length first) when not. ldlen threw on a null array before the branch, so the
// array is not null there. The operands are int32 or native ints: the validated stack compares a length, converted to
// either, only with another such or, as a native int, with an address, which bounds nothing; a length, below 2^31,
// converts to the same value. A branch whose edges both reach one block bounds nothing.
//
// A bound holds where an instruction starts when it holds along every path to it: the greatest solution of In(b) = the
// intersection, over b's predecessors p, of In(p) less the bounds on the slots p stores, plus the bound p's branch gives
// along the edge to b; within a block, a store ends the bounds on its slot from the next instruction on. The method's
// entry, each handler's first block and each filter's, which no edge enters, begin with none, as control enters a
// handler from wherever its protected block throws or leaves. A leave's edge skips the finally handlers it runs, so their edges
// (FinallyPredecessors) count too: no bound reaches past a finally, which may store either slot. A slot whose address
// the method takes can change without a store instruction, so it bounds nothing; only reached blocks' instructions count.
internal sealed class ArrayIndexBoundsAnalysis(IStackEffectResolver stackEffects) : IArrayIndexBoundsAnalysis
{
    private readonly IStackEffectResolver _stackEffects = stackEffects ??
        throw new ArgumentNullException(nameof(stackEffects));

    public IReadOnlyDictionary<int, ImmutableHashSet<ArrayIndexBound>> BoundsAt(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> offsets)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(offsets);
        var bounds = new Dictionary<int, ImmutableHashSet<ArrayIndexBound>>();
        if (offsets.Count == 0) return bounds;
        var graph = controlFlow.Graph;
        var reached = graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index)).ToArray();
        var exposed = ExposedSlots.Of([.. reached.SelectMany(static block => block.Instructions)]);
        var guards = new Dictionary<int, (int Successor, ArrayIndexBound Bound)>();
        var kills = new Dictionary<int, HashSet<Slot>>();
        foreach (var block in reached)
        {
            if (Guard(controlFlow, block, exposed) is { } guard) guards[block.Index] = guard;
            var stored = block.Instructions.Select(Stored).OfType<Slot>().ToHashSet();
            if (stored.Count != 0) kills[block.Index] = stored;
        }
        var entries = guards.Count == 0 ? null : Solve(graph, guards, kills);
        foreach (var block in reached)
        {
            var holding = entries?.GetValueOrDefault(block.Index) ?? [];
            foreach (var instruction in block.Instructions)
            {
                if (offsets.Contains(instruction.Offset)) bounds[instruction.Offset] = holding;
                if (Stored(instruction) is { } slot && !holding.IsEmpty)
                {
                    holding = holding.Except(holding.Where(bound => bound.Array == slot || bound.Index == slot));
                }
            }
        }
        return bounds;
    }

    // The bound the block's last instruction gives along one of its edges, and that edge's block.
    private (int Successor, ArrayIndexBound Bound)? Guard(ValidatedControlFlowGraph controlFlow, BasicBlock block, HashSet<Slot> exposed)
    {
        var branch = block.Instructions[^1];
        if (branch.Operation is not (CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
            CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfLessThanOrEqualUnsigned))
        {
            return null;
        }
        // The validator records the stack each reached instruction starts with; a branch's has its two operands.
        var stack = controlFlow.InstructionEntryStacks[branch.Offset];
        if (stack[^1] is not (CliValueKind.I4 or CliValueKind.NativeInt) || stack[^2] is not (CliValueKind.I4 or CliValueKind.NativeInt))
        {
            return null;
        }
        var values = Values(controlFlow, block, exposed);
        if (values.Count < 2) return null;
        var lengthFirst = branch.Operation is CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfLessThanOrEqualUnsigned;
        var (index, length) = lengthFirst ? (values[^1], values[^2]) : (values[^2], values[^1]);
        if (index.Kind != ValueKind.Slot || length.Kind != ValueKind.Length) return null;
        var (taken, notTaken) = controlFlow.Graph.GetConditionalTargets(block.Index);
        if (taken == notTaken) return null;
        var holdsWhenTaken = branch.Operation is CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfGreaterThanUnsigned;
        return (holdsWhenTaken ? taken : notTaken, new ArrayIndexBound(length.Slot, index.Slot));
    }

    // What each value on the stack is where the block's last instruction starts, top last: a slot's value, read since
    // the block last stored the slot, or the length of a slot's array; anything else is unknown.
    private List<Value> Values(ValidatedControlFlowGraph controlFlow, BasicBlock block, HashSet<Slot> exposed)
    {
        var values = new List<Value>();
        foreach (var instruction in block.Instructions.AsSpan(0, block.Instructions.Length - 1))
        {
            // Only reached blocks are followed, and the validator records the stack each of their instructions starts with.
            var depth = controlFlow.InstructionEntryStacks[instruction.Offset].Length;
            if (values.Count != depth)
            {
                values.Clear();
                values.AddRange(Enumerable.Repeat(Value.Unknown, depth));
            }
            switch (instruction.Operation)
            {
                case CilOperation.LoadLocal or CilOperation.LoadArgument:
                    var loaded = new Slot(instruction.Operation == CilOperation.LoadArgument, ((CilOperand.Index)instruction.Operand!).Value);
                    values.Add(exposed.Contains(loaded) ? Value.Unknown : new Value(ValueKind.Slot, loaded));
                    continue;
                case CilOperation.StoreLocal or CilOperation.StoreArgument:
                    var slot = Stored(instruction)!.Value;
                    values.RemoveAt(values.Count - 1);
                    // A value read from the slot before the store is its old one.
                    for (var index = 0; index < values.Count; index++)
                    {
                        if (values[index].Kind != ValueKind.Unknown && values[index].Slot == slot) values[index] = Value.Unknown;
                    }
                    continue;
                case CilOperation.Duplicate:
                    values.Add(values[^1]);
                    continue;
                case CilOperation.LoadArrayLength when values[^1].Kind == ValueKind.Slot:
                    values[^1] = values[^1] with { Kind = ValueKind.Length };
                    continue;
                case CilOperation.ConvertInt32 or CilOperation.ConvertInt32Unsigned or CilOperation.ConvertInt64 or
                    CilOperation.ConvertInt64Unsigned or CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt
                    when values[^1].Kind == ValueKind.Length:
                    continue;
            }
            if (_stackEffects.Resolve(instruction) is not var (pops, pushes))
            {
                // An instruction this does not follow ends what the stack can say; the next one's depth resets it.
                values.Clear();
                continue;
            }
            values.RemoveRange(values.Count - pops, pops);
            values.AddRange(Enumerable.Repeat(Value.Unknown, pushes));
        }
        return values;
    }

    private static Dictionary<int, ImmutableHashSet<ArrayIndexBound>> Solve(
        ControlFlowGraph graph,
        Dictionary<int, (int Successor, ArrayIndexBound Bound)> guards,
        Dictionary<int, HashSet<Slot>> kills)
    {
        var reachable = graph.ReachableBlocks;
        var roots = new HashSet<int> { graph.Entry.Index };
        foreach (var region in graph.MethodBody.ExceptionRegions)
        {
            roots.Add(graph.GetBlockAtOffset(region.HandlerOffset).Index);
            // A filter's first block is a root even when a branch within the filter also enters it.
            if (region.FilterOffset is int filter) roots.Add(graph.GetBlockAtOffset(filter).Index);
        }
        // null stands for every bound, where the greatest solution starts; a root holds none.
        var entries = new Dictionary<int, ImmutableHashSet<ArrayIndexBound>?>();
        foreach (var block in reachable) entries[block] = roots.Contains(block) ? [] : null;
        var order = reachable.Order().ToArray();
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var block in order)
            {
                if (roots.Contains(block)) continue;
                ImmutableHashSet<ArrayIndexBound>? meet = null;
                foreach (var predecessor in graph.Predecessors[block].Concat(graph.FinallyPredecessors[block]))
                {
                    if (!reachable.Contains(predecessor)) continue;
                    if (entries[predecessor] is not { } holding) continue;
                    var exit = kills.TryGetValue(predecessor, out var stored)
                        ? holding.Except(holding.Where(bound => stored.Contains(bound.Array) || stored.Contains(bound.Index)))
                        : holding;
                    if (guards.TryGetValue(predecessor, out var guard) && guard.Successor == block) exit = exit.Add(guard.Bound);
                    meet = meet is null ? exit : meet.Intersect(exit);
                }
                if (meet is null || entries[block] is { } previous && previous.SetEquals(meet)) continue;
                entries[block] = meet;
                changed = true;
            }
        }
        // Reaching starts only at the roots and follows only these edges, so every other reached block has a reached
        // predecessor, and by induction from the roots each has a solution by now.
        return entries.ToDictionary(static entry => entry.Key, static entry => entry.Value!);
    }

    private static Slot? Stored(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index local } => new(false, local.Value),
        { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index argument } => new(true, argument.Value),
        _ => null,
    };

    private enum ValueKind
    {
        Unknown,
        // The value a slot holds.
        Slot,
        // The length of the array a slot holds.
        Length,
    }

    private readonly record struct Value(ValueKind Kind, Slot Slot)
    {
        public static Value Unknown => default;
    }
}
