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

// A local or argument that something already found non-null holds a non-null reference until the method stores it
// again, so an access of its value needs no null check. A branch on it proves it in the block that only the branch's
// non-null outcome enters: brtrue and brfalse of the value loaded right before the branch, or stored by dup and stloc
// right before it, and beq and bne.un of it against ldnull. An access that throws on null proves it from that access
// on: a field access, callvirt, an array element access, ldlen, and a static runtime intrinsic that checks the array it
// takes first (MemoryMarshal.GetArrayDataReference, as the vectorized loops and Span's array constructors call it, and
// Array's InternalGetValue and InternalPrimitiveElementType). A store of a value known non-null proves it, as do newobj
// of a class, newarr, ldstr and a load of a field that never holds null (CilMethodBody.NonNullFields). An access also
// proves the slots the block stored the same loaded value to (SlotCopyRecorder). Within a block a fact lasts until a store of
// the slot. It reaches the blocks the block dominates when the block stores the slot nowhere after the fact and none of
// them stores it: a path from the block to one of them that does not pass through the block again stays among the
// blocks it dominates, and a path through the block again is proven again there. A handler or filter's first block
// roots the dominance, so no fact reaches a handler. A slot whose address the method takes can change without a store,
// so it is not followed. A direct call of an instance method checks nothing; one whose object is known non-null tells
// the receiver prover so. A known-argument copy's argument fixed to an object, a delegate or what newobj makes
// (KnownArgumentSet), is that object at every call that reaches the copy; one the method never stores holds it
// everywhere, handlers included. So does an argument no caller passes null (CilMethodBody.NonNullArguments, which the
// program's reducer found); one the method stores is non-null from its start, where no branch enters, to the first
// store.
//
// Cost: one walk of the instructions, one of the dominator tree, and a binary search over a slot's sorted store blocks
// for each fact that could reach further.
internal sealed class CheckedSlotNullCheckPlanner(
    IControlFlowDominanceAnalyzer dominance,
    IStackEffectResolver stackEffects,
    ICalledMethodResolver calledMethods,
    IObjectReferenceAccesses accesses,
    IAddressTakenVariableFinder addressTaken,
    ISlotCopyRecorder slotCopies) : IObjectNullCheckPlanner
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ??
        throw new ArgumentNullException(nameof(dominance));
    private readonly IStackEffectResolver _stackEffects = stackEffects ??
        throw new ArgumentNullException(nameof(stackEffects));
    private readonly ICalledMethodResolver _calledMethods = calledMethods ??
        throw new ArgumentNullException(nameof(calledMethods));
    private readonly IObjectReferenceAccesses _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IAddressTakenVariableFinder _addressTaken = addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));
    private readonly ISlotCopyRecorder _slotCopies = slotCopies ?? throw new ArgumentNullException(nameof(slotCopies));

    public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var graph = controlFlow.Graph;
        var exposed = _addressTaken.Find(graph.MethodBody.Instructions);
        var tree = DominatorTreeWalk.Of(graph, _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks));
        var stores = StoreBlocks(graph, tree, exposed);
        var finallyStored = FinallyStored(graph.MethodBody);
        var tested = TestedSlots(controlFlow, exposed);
        var proven = ImmutableHashSet.CreateBuilder<int>();
        var stored = graph.MethodBody.Instructions.Select(Stored).OfType<Slot>().ToHashSet();
        // How many blocks on the tree path to the current block proved each slot for the blocks they dominate; a fixed
        // object argument counts once throughout.
        var inherited = FixedObjectArguments(graph.MethodBody, exposed, stored).ToDictionary(static slot => slot, static _ => 1);
        var entered = EnteredNonNullArguments(graph);
        var pending = new Stack<(int Block, List<Slot>? Passed)>();
        foreach (var root in tree.Roots) pending.Push((root, null));
        while (pending.TryPop(out var visit))
        {
            if (visit.Passed is { } passed)
            {
                foreach (var slot in passed) inherited[slot]--;
                continue;
            }
            var block = graph.GetBlock(visit.Block);
            var known = PlanBlock(controlFlow, block, tested.TryGetValue(block.Index, out var slotTested) ? slotTested : null,
                block.Index == graph.Entry.Index ? entered : [], inherited, exposed, proven);
            // What the block knows at its end reaches the blocks it dominates where none of them stores the slot.
            var reaching = known.Where(slot => !finallyStored.Contains(slot) &&
                (!stores.TryGetValue(slot, out var blocks) || !tree.StrictlyDominatesAny(block.Index, blocks))).ToList();
            foreach (var slot in reaching) inherited[slot] = inherited.GetValueOrDefault(slot) + 1;
            pending.Push((block.Index, reaching));
            foreach (var child in tree.Children(block.Index)) pending.Push((child, null));
        }
        return proven.ToImmutable();
    }

    // The arguments a known-argument copy fixes to an object, and those no caller passes null, that the method neither
    // stores nor takes the address of.
    private static IEnumerable<Slot> FixedObjectArguments(CilMethodBody body, HashSet<Slot> exposed, HashSet<Slot> stored)
    {
        IEnumerable<int> objects = body.MethodInstance?.KnownArguments is { } known
            ? known.Arguments.Where(static argument => argument.Value is KnownExactObject or KnownDelegateObject)
                .Select(static argument => argument.Index)
            : [];
        return objects.Union(body.NonNullArguments)
            .Select(static index => new Slot(true, index))
            .Where(slot => !exposed.Contains(slot) && !stored.Contains(slot));
    }

    // The arguments no caller passes null, non-null from the start, when no branch enters it, to their first store (a
    // load of one whose address the method takes says nothing, as for every such slot).
    private static Slot[] EnteredNonNullArguments(ControlFlowGraph graph) =>
        graph.Predecessors[graph.Entry.Index].IsEmpty
            ? [.. graph.MethodBody.NonNullArguments.Select(static index => new Slot(true, index))]
            : [];

    // The slots each block's own instructions store, by the slot, as the blocks' positions in the dominator tree's walk,
    // sorted.
    private static Dictionary<Slot, int[]> StoreBlocks(ControlFlowGraph graph, DominatorTreeWalk tree, HashSet<Slot> exposed)
    {
        var stores = new Dictionary<Slot, List<int>>();
        foreach (var block in graph.Blocks.Where(block => tree.Covers(block.Index)))
        {
            foreach (var instruction in block.Instructions)
            {
                if (Stored(instruction) is not { } slot || exposed.Contains(slot)) continue;
                if (!stores.TryGetValue(slot, out var blocks)) stores[slot] = blocks = [];
                blocks.Add(tree.Position(block.Index));
            }
        }
        return stores.ToDictionary(static entry => entry.Key, static entry => entry.Value.Order().ToArray());
    }

    // The slots a finally handler stores. A leave's edge goes straight to its target, past the finally handlers it runs,
    // so what they store reaches blocks the leave's block dominates unseen: such a slot keeps no fact past its block.
    // Each handler marks its instructions' range once and one sum over the instructions finds those inside any.
    private static HashSet<Slot> FinallyStored(CilMethodBody body)
    {
        var instructions = body.Instructions;
        var depth = new int[instructions.Length + 1];
        foreach (var region in body.ExceptionRegions.Where(static region => region.Kind == CilExceptionRegionKind.Finally))
        {
            depth[First(instructions, region.HandlerOffset)]++;
            depth[First(instructions, region.HandlerOffset + region.HandlerLength)]--;
        }
        var stored = new HashSet<Slot>();
        var inside = 0;
        for (var index = 0; index < instructions.Length; index++)
        {
            inside += depth[index];
            if (inside > 0 && Stored(instructions[index]) is { } slot) stored.Add(slot);
        }
        return stored;
    }

    // The index of the first instruction at or after the offset.
    private static int First(ImmutableArray<CilInstruction> instructions, int offset)
    {
        var (low, high) = (0, instructions.Length);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (instructions[middle].Offset < offset) low = middle + 1;
            else high = middle;
        }
        return low;
    }

    // For each block only a null test's non-null outcome enters, the slot the test found non-null.
    private static Dictionary<int, Slot> TestedSlots(ValidatedControlFlowGraph controlFlow, HashSet<Slot> exposed)
    {
        var graph = controlFlow.Graph;
        var tested = new Dictionary<int, Slot>();
        foreach (var block in graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index)))
        {
            if (NullTest(controlFlow, block) is not var (slot, nonNullTaken) || exposed.Contains(slot)) continue;
            var (taken, notTaken) = graph.GetConditionalTargets(block.Index);
            var entered = nonNullTaken ? taken : notTaken;
            if (taken != notTaken && entered != block.Index && graph.SolePredecessor(entered) == block.Index)
            {
                tested[entered] = slot;
            }
        }
        return tested;
    }

    // The slot a block's closing branch tests against null, and whether the branch is taken where it is not null.
    private static (Slot Slot, bool NonNullTaken)? NullTest(ValidatedControlFlowGraph controlFlow, BasicBlock block)
    {
        var instructions = block.Instructions;
        var branch = block.Terminator;
        if (!controlFlow.InstructionEntryStacks.TryGetValue(branch.Offset, out var stack))
        {
            return null;
        }
        switch (branch.Operation)
        {
            case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse when stack is [.., CliValueKind.ManagedReference]:
                var nonNullTaken = branch.Operation == CilOperation.BranchIfTrue;
                if (instructions is [.., var load, _] && Loaded(load) is { } loaded) return (loaded, nonNullTaken);
                if (instructions is [.., { Operation: CilOperation.Duplicate }, var store, _] && Stored(store) is { } stored)
                {
                    return (stored, nonNullTaken);
                }
                return null;
            case CilOperation.BranchIfEqual or CilOperation.BranchIfNotEqual
                when stack is [.., CliValueKind.ManagedReference, CliValueKind.ManagedReference] &&
                    instructions is [.., var first, var second, _] &&
                    (first.Operation == CilOperation.LoadNull ? Loaded(second) : second.Operation == CilOperation.LoadNull ? Loaded(first) : null)
                    is { } compared:
                return (compared, branch.Operation == CilOperation.BranchIfNotEqual);
            default:
                return null;
        }
    }

    // Proves the block's accesses of known non-null values and returns the slots it finds non-null itself that it does
    // not store after: its null test's slot and the ones it dereferences or stores a non-null value to. What its
    // dominators found reaches the blocks it dominates already.
    private HashSet<Slot> PlanBlock(
        ValidatedControlFlowGraph controlFlow,
        BasicBlock block,
        Slot? tested,
        Slot[] entered,
        Dictionary<Slot, int> inherited,
        HashSet<Slot> exposed,
        ImmutableHashSet<int>.Builder proven)
    {
        // A dominator's fact reaches only blocks that never store the slot, so only the block's own facts can end.
        var local = new HashSet<Slot>(entered);
        if (tested is { } testedSlot) local.Add(testedSlot);
        var origins = new List<Origin>();
        var copies = new Dictionary<Slot, HashSet<Slot>>();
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
            if (_accesses.Of(instruction) is ({ } depth, var checks) && stack[^depth] == CliValueKind.ManagedReference)
            {
                switch (origins[^depth])
                {
                    case { Kind: OriginKind.NonNull }:
                        proven.Add(instruction.Offset);
                        break;
                    case { Kind: OriginKind.Loaded, Slot: var slot } when checks:
                        // An access through a null reference throws, so past it the slot and its copies hold a non-null one.
                        var held = copies.TryGetValue(slot, out var same) ? same : [slot];
                        local.UnionWith(held);
                        for (var index = 0; index < origins.Count; index++)
                        {
                            if (origins[index] is { Kind: OriginKind.Loaded } other && held.Contains(other.Slot)) origins[index] = Origin.NonNull;
                        }
                        break;
                }
            }
            Track(instruction, origins, local, copies, inherited, exposed, controlFlow.Graph.MethodBody.NonNullFields);
        }
        return local;
    }

    private void Track(
        CilInstruction instruction,
        List<Origin> origins,
        HashSet<Slot> local,
        Dictionary<Slot, HashSet<Slot>> copies,
        Dictionary<Slot, int> inherited,
        HashSet<Slot> exposed,
        ImmutableHashSet<EntityKey> nonNullFields)
    {
        // A branch only pops its operands; the tracked stack is as deep as the validated one here, so they are there.
        if (BranchOperands(instruction.Operation) is { } operands)
        {
            origins.RemoveRange(origins.Count - operands, operands);
            return;
        }
        if (_stackEffects.Resolve(instruction) is not var (pops, pushes))
        {
            // An instruction this does not follow ends what the tracked stack can say.
            origins.Clear();
            return;
        }
        switch (instruction.Operation)
        {
            case CilOperation.LoadLocal or CilOperation.LoadArgument:
                var loaded = Loaded(instruction)!.Value;
                origins.Add(exposed.Contains(loaded) ? Origin.Unknown
                    : local.Contains(loaded) || inherited.GetValueOrDefault(loaded) > 0 ? Origin.NonNull
                    : new Origin(OriginKind.Loaded, loaded));
                return;
            case CilOperation.StoreLocal or CilOperation.StoreArgument:
                var slot = Stored(instruction)!.Value;
                var value = origins[^1];
                origins.RemoveAt(origins.Count - 1);
                if (value.Kind == OriginKind.NonNull && !exposed.Contains(slot)) local.Add(slot);
                else local.Remove(slot);
                _slotCopies.Record(copies, slot, value.Kind == OriginKind.Loaded && !exposed.Contains(slot) ? value.Slot : null);
                // A value loaded from the slot before the store still holds the old one.
                for (var index = 0; index < origins.Count; index++)
                {
                    if (origins[index] is { Kind: OriginKind.Loaded } old && old.Slot == slot) origins[index] = Origin.Unknown;
                }
                return;
            case CilOperation.Duplicate:
                origins.Add(origins[^1]);
                return;
        }
        var result = Creates(instruction, nonNullFields) ? Origin.NonNull : Origin.Unknown;
        origins.RemoveRange(origins.Count - pops, pops);
        for (var push = 0; push < pushes; push++) origins.Add(result);
    }

    // Whether the instruction pushes a reference that is never null. A newobj gets here only once its constructor
    // resolved, for its stack effect. A load of a field the body's NonNullFields names gives one (the program's
    // reducer found every store of it stores one, and the object or class initialized before any load).
    private bool Creates(CilInstruction instruction, ImmutableHashSet<EntityKey> nonNullFields) => instruction.Operation switch
    {
        CilOperation.LoadString or CilOperation.NewArray => true,
        CilOperation.NewObject => !_calledMethods.Resolve(instruction)!.DeclaringType.IsValueType,
        CilOperation.LoadField or CilOperation.LoadStaticField =>
            !nonNullFields.IsEmpty && nonNullFields.Contains(CilOperands.FieldKey(instruction.Operand)),
        _ => false,
    };

    private static int? BranchOperands(CilOperation operation) => operation switch
    {
        CilOperation.Branch => 0,
        CilOperation.BranchIfTrue or CilOperation.BranchIfFalse => 1,
        >= CilOperation.BranchIfEqual and <= CilOperation.BranchIfLessThanOrEqualUnsigned => 2,
        _ => null,
    };

    // The argument or local an ldarg or ldloc reads.
    private static Slot? Loaded(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index local } => new(false, local.Value),
        { Operation: CilOperation.LoadArgument, Operand: CilOperand.Index argument } => new(true, argument.Value),
        _ => null,
    };

    private static Slot? Stored(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index local } => new(false, local.Value),
        { Operation: CilOperation.StoreArgument, Operand: CilOperand.Index argument } => new(true, argument.Value),
        _ => null,
    };

    private enum OriginKind
    {
        Unknown,
        NonNull,
        // A local or argument's value not yet known non-null.
        Loaded,
    }

    private readonly record struct Origin(OriginKind Kind, Slot Slot)
    {
        public static Origin Unknown => default;
        public static Origin NonNull => new(OriginKind.NonNull, default);
    }
}
