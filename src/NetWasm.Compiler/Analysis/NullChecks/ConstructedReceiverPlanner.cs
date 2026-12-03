// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks;

internal interface IConstructedReceiverPlanner
{
    // The offsets of the field accesses, callvirts and direct constructor calls
    // whose object cannot be null.
    ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow, bool thisIsNonNull);
}

// newobj never produces null, so an access of the object it pushed, or of a copy
// dup made, needs no null check; nor does an access through a local or argument
// that the block itself stored such an object to, or that is stored exactly once,
// with such an object, in a block that dominates the access's own and so ran
// before it. A this that the callers have proven non-null, as a method's is when
// every call of it checks or proves its receiver, counts as such an object while
// the method never stores to it or exposes its address. A handler or filter
// begins where control arrives from wherever its protected block throws, and
// the dominance roots each of their first blocks, so no store in a protected
// block proves a read in its handler, and their stacks start unknown. Any other
// block starts with what all its predecessors left on the stack, as a receiver
// pushed before an argument with branches in it (an inlined range check) reaches
// the call after them, when each predecessor came first in reverse postorder; a
// loop's back edge leaves the block's stack unknown. A value carried from another
// block keeps the block that loaded it, and a store to its slot on the way makes
// it unknown, so only the block that loaded it decides what it held.
internal sealed class ConstructedReceiverPlanner(
    IControlFlowDominanceAnalyzer dominance,
    IStackEffectResolver stackEffects,
    ICalledMethodResolver calledMethods) : IConstructedReceiverPlanner
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ??
        throw new ArgumentNullException(nameof(dominance));
    private readonly IStackEffectResolver _stackEffects = stackEffects ??
        throw new ArgumentNullException(nameof(stackEffects));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));

    public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow, bool thisIsNonNull)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var graph = controlFlow.Graph;
        var body = graph.MethodBody;
        var exposed = body.Instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress)
            .Select(static instruction => new Slot(instruction.Operation == CilOperation.LoadArgumentAddress,
                ((CilOperand.Index)instruction.Operand).Value))
            .ToHashSet();
        var stores = body.Instructions.Select(Stored).OfType<Slot>().GroupBy(static slot => slot)
            .ToDictionary(static group => group.Key, static group => group.Count());
        var thisSlot = new Slot(true, 0);
        var thisHolds = thisIsNonNull && !exposed.Contains(thisSlot) && !stores.ContainsKey(thisSlot);
        var proven = ImmutableHashSet.CreateBuilder<int>();
        // Slots stored once, with a constructed object, by block.
        var constructedStores = new Dictionary<Slot, int>();
        var unproven = new List<(int LoadedIn, int Offset, Slot Slot)>();
        // What each visited block leaves on the stack for the blocks it falls or branches into.
        var exits = new Dictionary<int, List<Origin>>();
        foreach (var block in VisitOrder(graph).Select(graph.GetBlock))
        {
            var origins = EntryOrigins(controlFlow, block, exits);
            // What this block last stored to each slot.
            var stored = new Dictionary<Slot, Origin>();
            foreach (var instruction in block.Instructions)
            {
                if (!controlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack))
                {
                    origins.Clear();
                    continue;
                }
                if (origins.Count != stack.Length)
                {
                    origins.Clear();
                    origins.AddRange(Enumerable.Repeat(Origin.Unknown, stack.Length));
                }
                if (ReceiverDepth(instruction) is > 0 and var depth && stack[^depth] == CliValueKind.ManagedReference)
                {
                    switch (origins[^depth])
                    {
                        case { Kind: OriginKind.Constructed }:
                        case { Kind: OriginKind.This } when thisHolds:
                            proven.Add(instruction.Offset);
                            break;
                        case { Kind: OriginKind.Loaded, Slot: var slot, Block: var loadedIn }:
                            unproven.Add((loadedIn, instruction.Offset, slot));
                            break;
                    }
                }
                // A branch takes its operands off the top; what lies beneath them is what its targets start with.
                if (instruction.Offset == block.Terminator.Offset && BranchPops(instruction) is { } taken && origins.Count >= taken)
                {
                    exits[block.Index] = origins.GetRange(0, origins.Count - taken);
                }
                Track(instruction, origins, stored, block.Index, stores, exposed, constructedStores, thisHolds);
            }
            exits.TryAdd(block.Index, origins);
        }
        if (unproven.Count != 0 && constructedStores.Count != 0)
        {
            // A value loaded before its block stored the slot is the one that block
            // entered with: proven when the slot's one store is in another block that
            // dominates the one that loaded it.
            var dominators = _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
            foreach (var (block, offset, slot) in unproven)
            {
                if (constructedStores.TryGetValue(slot, out var storeBlock) && storeBlock != block &&
                    dominators[block].Contains(storeBlock))
                {
                    proven.Add(offset);
                }
            }
        }
        return proven.ToImmutable();
    }

    // Reverse postorder over normal edges from the entry, so every predecessor a block
    // has outside a loop comes before it; then the reachable blocks only exceptional
    // edges reach (handlers and filters), in order.
    private static List<int> VisitOrder(ControlFlowGraph graph)
    {
        var order = new List<int>(graph.Blocks.Length);
        var seen = new HashSet<int> { graph.Entry.Index };
        var pending = new Stack<(int Block, int Next)>();
        pending.Push((graph.Entry.Index, 0));
        while (pending.TryPop(out var frame))
        {
            var successors = graph.Successors[frame.Block];
            if (frame.Next < successors.Length)
            {
                pending.Push((frame.Block, frame.Next + 1));
                var successor = successors[frame.Next];
                if (graph.ReachableBlocks.Contains(successor) && seen.Add(successor)) pending.Push((successor, 0));
                continue;
            }
            order.Add(frame.Block);
        }
        order.Reverse();
        order.AddRange(graph.Blocks.Select(static block => block.Index)
            .Where(index => graph.ReachableBlocks.Contains(index) && !seen.Contains(index)));
        return order;
    }

    // What a block starts with on its stack: where its reachable predecessors all left
    // as many values as it holds, each position's origin when they agree on it. A
    // predecessor not yet visited, a handler or filter's first block and a block
    // without an entry stack start unknown.
    private static List<Origin> EntryOrigins(
        ValidatedControlFlowGraph controlFlow,
        BasicBlock block,
        Dictionary<int, List<Origin>> exits)
    {
        var graph = controlFlow.Graph;
        if (!controlFlow.InstructionEntryStacks.TryGetValue(block.Instructions[0].Offset, out var stack) || stack.IsEmpty)
        {
            return [];
        }
        List<Origin>? meet = null;
        if (graph.ExceptionalPredecessors[block.Index].IsEmpty)
        {
            foreach (var predecessor in graph.Predecessors[block.Index].Where(graph.ReachableBlocks.Contains))
            {
                if (!exits.TryGetValue(predecessor, out var exit) || exit.Count != stack.Length)
                {
                    meet = null;
                    break;
                }
                if (meet is null)
                {
                    meet = [.. exit];
                    continue;
                }
                for (var index = 0; index < meet.Count; index++)
                {
                    if (meet[index] != exit[index]) meet[index] = Origin.Unknown;
                }
            }
        }
        return meet ?? [.. Enumerable.Repeat(Origin.Unknown, stack.Length)];
    }

    // How many values a branch pops; the stack-effect table follows only the one-operand
    // conditional branches, as a branch ends what a straight run of instructions can say.
    private static int? BranchPops(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.Branch => 0,
        CilOperation.BranchIfTrue or CilOperation.BranchIfFalse => 1,
        CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual or CilOperation.BranchIfGreaterThanSigned or
            CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualSigned or
            CilOperation.BranchIfGreaterThanOrEqualUnsigned or CilOperation.BranchIfLessThanSigned or
            CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfLessThanOrEqualSigned or
            CilOperation.BranchIfLessThanOrEqualUnsigned => 2,
        _ => null,
    };

    // How deep beneath the top of the stack an access's object reference lies. A
    // method called directly, as a chained constructor or `this.Ensure(4)` is, takes
    // its object as a receiver too, which tells the receiver prover what this it passes.
    private int ReceiverDepth(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.LoadField or CilOperation.LoadFieldAddress => 1,
        CilOperation.StoreField => 2,
        CilOperation.CallVirtual when _calledMethods.Resolve(instruction) is { Definition.IsStatic: false } callee =>
            callee.Signature.ParameterTypes.Length + 1,
        CilOperation.Call when _calledMethods.Resolve(instruction) is { } callee && ConstructorReceivers.IsClassInstanceMethod(callee) =>
            callee.Signature.ParameterTypes.Length + 1,
        _ => 0,
    };

    private void Track(
        CilInstruction instruction,
        List<Origin> origins,
        Dictionary<Slot, Origin> stored,
        int block,
        Dictionary<Slot, int> stores,
        HashSet<Slot> exposed,
        Dictionary<Slot, int> constructedStores,
        bool thisHolds)
    {
        if (_stackEffects.Resolve(instruction) is not var (pops, pushes))
        {
            // An instruction this does not follow ends what the tracked stack can say.
            origins.Clear();
            return;
        }
        switch (instruction.Operation)
        {
            case CilOperation.LoadLocal or CilOperation.LoadArgument:
                var loaded = Loaded(instruction);
                origins.Add(stored.TryGetValue(loaded, out var held)
                    ? held
                    : loaded == new Slot(true, 0) ? Origin.This : new Origin(OriginKind.Loaded, loaded, block));
                return;
            case CilOperation.StoreLocal or CilOperation.StoreArgument:
                var slot = Stored(instruction)!.Value;
                var value = origins[^1];
                origins.RemoveAt(origins.Count - 1);
                // A slot exposed by address can change without a store instruction. A
                // proven this stored to a local, as inlining a chained constructor
                // spills it, is as good as a constructed object.
                var constructed = (value.Kind == OriginKind.Constructed || value.Kind == OriginKind.This && thisHolds) &&
                    !exposed.Contains(slot);
                stored[slot] = constructed ? Origin.Constructed : Origin.Unknown;
                if (constructed && stores[slot] == 1) constructedStores[slot] = block;
                // A value loaded from the slot before the store still holds the old one.
                for (var index = 0; index < origins.Count; index++)
                {
                    if (origins[index] is { Kind: OriginKind.Loaded or OriginKind.This } old && old.Slot == slot)
                    {
                        origins[index] = Origin.Unknown;
                    }
                }
                return;
            case CilOperation.Duplicate:
                origins.Add(origins[^1]);
                return;
        }
        origins.RemoveRange(origins.Count - pops, pops);
        for (var push = 0; push < pushes; push++)
        {
            origins.Add(instruction.Operation == CilOperation.NewObject &&
                _calledMethods.Resolve(instruction) is { DeclaringType.IsValueType: false }
                ? Origin.Constructed
                : Origin.Unknown);
        }
    }

    // The argument or local an ldarg or ldloc reads.
    private static Slot Loaded(CilInstruction instruction) =>
        new(instruction.Operation == CilOperation.LoadArgument, ((CilOperand.Index)instruction.Operand!).Value);

    private static Slot? Stored(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index local } => new(false, local.Value),
        { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index argument } => new(true, argument.Value),
        _ => null,
    };

    private enum OriginKind
    {
        Unknown,
        // An object newobj just produced.
        Constructed,
        // The method's argument 0.
        This,
        // A local or argument read before the block that read it stored it.
        Loaded,
    }

    // For a loaded value, the block that loaded it.
    private readonly record struct Origin(OriginKind Kind, Slot Slot, int Block)
    {
        public static Origin Unknown => default;
        public static Origin Constructed => new(OriginKind.Constructed, default, 0);
        public static Origin This => new(OriginKind.This, new Slot(true, 0), 0);
    }
}
