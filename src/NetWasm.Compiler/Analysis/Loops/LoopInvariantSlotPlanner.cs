// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ILoopInvariantSlotPlanner
{
    // The loops whose null checks of locals and arguments they never change a test ahead of them would prove.
    ImmutableArray<InvariantSlotLoop> Plan(ValidatedControlFlowGraph controlFlow);
}

// A local or argument a loop's test reads: an object or array, or, where Element is set, a managed address of an
// Element. StoredPast: an object or array the method stores in a block the loop's condition dominates, past the loop.
internal sealed record InvariantSlot(bool IsArgument, int Index, CliTypeIdentity? Element, bool StoredPast);

// A loop entered by the jump just before Head into its condition at Condition, and at Entries, the other branches into
// it from outside, all to its condition; Back is its last instruction, the branch back to Head. Nested: it holds a loop.
// Ranges: where set, the test of its element accesses' ranges that follows the slots' tests, and the marks of the
// copy's accesses it proves.
internal sealed record InvariantSlotLoop(
    int Head, int Condition, int Back, ImmutableArray<int> Entries, ImmutableArray<InvariantSlot> Slots, bool Nested)
{
    public Arrays.LoopElementRanges? Ranges { get; init; }
}

// The null-check proofs prove an access of a local or argument's value where something before it on every path showed
// it non-null. A loop that never stores the slot reads one value on every iteration, but its first access each
// iteration is reached from the iteration before as well as from ahead of the loop, so where nothing ahead of the loop
// showed the value non-null, every iteration checks it. A test of the slot ahead of the loop would prove them all.
//
// A loop here is one entered by a jump just before its head into its condition, as C# compiles for and while loops,
// whose other ways in from outside are branches to its condition, and whose copy, nops aside, fits the budget
// (LoopCopyCost). Its slots are the locals and arguments it never stores, whose address the method never takes (so
// nothing else changes them), that an access in it dereferences unproven: the value is loaded from the slot, directly
// or through dup, in the access's own block (the proofs follow a value from its load only within a block, so a test
// could not prove an access of one held on the stack across a branch), and the access is one the emitters check, an
// object access that checks its object (ObjectReferenceAccesses; a direct call's callee checks its receiver itself) or
// an aligned access through a managed address (CilAddressAccesses), which the null-check proofs leave unproven. A
// class's this is not among them: its callers prove it for the method as a whole (ReceiverProver), which these proofs
// of one body do not see. An address's Element is the type it points at, from the slot's declared type, for the mark
// that proves the copy's accesses through it; a slot whose type is not known, is open or is a pointer, is left out.
//
// The object proof learns a slot's test in the block only its non-null outcome enters and carries it to the blocks that
// block dominates, but no further than any of them storing the slot: where a loop's copy runs alone in the function
// (the method's twin holds the loop as written), the blocks past it are among them, so an object slot stored in a block
// the loop's condition dominates is StoredPast.
//
// Cost: one walk of the instructions for the loops and accesses, the stack origins and the two proofs once, and per loop
// binary searches over the sorted accesses and stores, then a walk of its accesses, which the budget bounds.
internal sealed class LoopInvariantSlotPlanner(
    IControlFlowDominanceAnalyzer dominance,
    IStackValueOriginAnalysis origins,
    IObjectReferenceAccesses objectAccesses,
    IObjectNullCheckPlanner? objects,
    IByRefNullCheckPlanner? addresses,
    Arrays.ILoopElementRangePlanner? ranges,
    int copyBudget) : ILoopInvariantSlotPlanner
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly IStackValueOriginAnalysis _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IObjectReferenceAccesses _objectAccesses = objectAccesses ?? throw new ArgumentNullException(nameof(objectAccesses));

    // An access the emitters check, at Index, of the value Slot held, through an address where Address.
    private readonly record struct Access(int Index, Slot Slot, bool Address);

    public ImmutableArray<InvariantSlotLoop> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentOutOfRangeException.ThrowIfNegative(copyBudget);
        if (objects is null && addresses is null && ranges is null) return [];
        var graph = controlFlow.Graph;
        var body = graph.MethodBody;
        var instructions = body.Instructions;
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        var loops = Loops(instructions, indices);
        if (loops.Count == 0) return [];
        // The element accesses a test of their counter's range ahead of a loop would prove; their arrays join its slots.
        var elementRanges = ranges?.Plan(controlFlow,
            [.. loops.Select(static loop => new Arrays.CountedLoopSpan(loop.Head, loop.Condition, loop.Back, loop.Entries.Count == 0))]) ??
            ImmutableDictionary<int, Arrays.LoopElementRanges>.Empty;
        var blockOf = BlockOf(graph, indices);

        var excluded = instructions
            .Where(static instruction => instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress)
            .Select(static instruction => new Slot(instruction.Operation == CilOperation.LoadArgumentAddress,
                ((CilOperand.Index)instruction.Operand).Value))
            .ToHashSet();
        // An argument a known-argument copy fixes to null throws at every access, which no test can spare.
        if (body.MethodInstance?.KnownArguments is { } known)
        {
            excluded.UnionWith(known.Arguments.Where(static argument => argument.Value is KnownNull)
                .Select(static argument => new Slot(true, argument.Index)));
        }
        var accesses = Accesses(controlFlow, excluded, blockOf);
        if (accesses.Count == 0 && elementRanges.Count == 0) return [];
        // What the proofs already prove needs no test.
        var proven = new HashSet<int>();
        if (accesses.Any(static access => !access.Address)) proven.UnionWith(objects!.Plan(controlFlow));
        if (accesses.Any(static access => access.Address)) proven.UnionWith(addresses!.Plan(controlFlow));
        accesses.RemoveAll(access => proven.Contains(instructions[access.Index].Offset));
        if (accesses.Count == 0 && elementRanges.Count == 0) return [];

        var stores = Stores(instructions);
        DominatorTree? dominators = null;
        DominatorTreeWalk? walk = null;
        Dictionary<Slot, int[]>? storeBlocks = null;
        var planned = ImmutableArray.CreateBuilder<InvariantSlotLoop>();
        foreach (var (head, condition, back, entries, nested) in loops)
        {
            var slots = new HashSet<Slot>();
            var addressed = new HashSet<Slot>();
            for (var at = First(accesses, head); at < accesses.Count && accesses[at].Index <= back; at++)
            {
                var access = accesses[at];
                if (StoredIn(stores, access.Slot, head, back)) continue;
                slots.Add(access.Slot);
                if (access.Address) addressed.Add(access.Slot);
            }
            // A range test reads its arrays' lengths, so each is tested for null ahead of it; an array no test can spare
            // (excluded) leaves the loop's ranges untested.
            var range = elementRanges.GetValueOrDefault(head);
            if (range is not null && range.Arrays.Any(array => excluded.Contains(new Slot(array.IsArgument, array.Index)))) range = null;
            if (range is not null) slots.UnionWith(range.Arrays.Select(static array => new Slot(array.IsArgument, array.Index)));
            if (slots.Count == 0) continue;
            var tested = ImmutableArray.CreateBuilder<InvariantSlot>(slots.Count);
            foreach (var slot in slots.OrderBy(static slot => slot.IsArgument).ThenBy(static slot => slot.Index))
            {
                if (addressed.Contains(slot))
                {
                    if (Addressed(body, slot) is { } element) tested.Add(new InvariantSlot(slot.IsArgument, slot.Index, element, false));
                    continue;
                }
                var storedPast = false;
                if (stores.ContainsKey(slot))
                {
                    dominators ??= _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
                    walk ??= DominatorTreeWalk.Of(graph, dominators);
                    storeBlocks ??= StoreBlocks(walk, stores, blockOf);
                    var conditionBlock = blockOf[condition];
                    // The condition is reachable: the loop's instructions are entered only through it, and one of them
                    // made an access.
                    storedPast = walk.StrictlyDominatesAny(conditionBlock, storeBlocks[slot]);
                }
                tested.Add(new InvariantSlot(slot.IsArgument, slot.Index, null, storedPast));
            }
            if (tested.Count != 0)
            {
                planned.Add(new InvariantSlotLoop(head, condition, back, [.. entries], tested.ToImmutable(), nested) { Ranges = range });
            }
        }
        return planned.ToImmutable();
    }

    // The loops of the shape, within the budget: a branch back at `back` to `head`, `br condition` just before the head
    // with the condition inside, and every other branch from outside into the loop a branch to its condition. Branches
    // are sorted by target, so each loop finds the branches into it by binary search; a loop holds another where a branch
    // inside it other than its own goes back to a point inside it.
    private List<(int Head, int Condition, int Back, List<int> Entries, bool Nested)> Loops(
        ImmutableArray<CilInstruction> instructions, Dictionary<int, int> indices)
    {
        var loops = new List<(int, int, int, List<int>, bool)>();
        if (!instructions.Any(static instruction => instruction.Operation == CilOperation.Branch)) return loops;
        var branches = Enumerable.Range(0, instructions.Length)
            .Where(index => instructions[index].Operand is CilOperand.BranchTarget)
            .Select(index => (Target: indices[((CilOperand.BranchTarget)instructions[index].Operand).Offset], Source: index))
            .OrderBy(static branch => branch.Target)
            .ToArray();
        var emitted = LoopCopyCost.EmittedBefore(instructions);
        for (var back = 2; back < instructions.Length; back++)
        {
            if (instructions[back] is not { Operand: CilOperand.BranchTarget { Offset: var headOffset } } ||
                indices[headOffset] is var head && (head < 1 || head >= back) ||
                instructions[head - 1] is not
                { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var conditionOffset } } ||
                indices[conditionOffset] is var condition && (condition <= head || condition > back) ||
                emitted[back + 1] - emitted[head] > copyBudget)
            {
                continue;
            }
            var entries = new List<int>();
            var nested = false;
            var shaped = true;
            for (var at = FirstTarget(branches, head); at < branches.Length && branches[at].Target <= back; at++)
            {
                var (target, source) = branches[at];
                if (source >= head && source <= back)
                {
                    nested |= source != back && target <= source;
                    continue;
                }
                if (target != condition)
                {
                    shaped = false;
                    break;
                }
                if (source != head - 1) entries.Add(source);
            }
            if (shaped) loops.Add((head, condition, back, entries, nested));
        }
        return loops;
    }

    // The accesses the emitters check of a local or argument's value, by instruction index, in order.
    private List<Access> Accesses(ValidatedControlFlowGraph controlFlow, HashSet<Slot> excluded, int[] blockOf)
    {
        var instructions = controlFlow.Graph.MethodBody.Instructions;
        var found = new List<Access>();
        StackValueOrigins? values = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (!controlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack)) continue;
            int depth;
            bool address;
            if (addresses is not null && !CilAddressAccesses.IsUnaligned(instructions, index) &&
                CilAddressAccesses.Depths(instruction.Operation) is [var only] && stack[^only] == CliValueKind.ManagedAddress)
            {
                (depth, address) = (only, true);
            }
            else if (objects is not null && _objectAccesses.Of(instruction) is ({ } objectDepth, true) &&
                stack[^objectDepth] == CliValueKind.ManagedReference)
            {
                (depth, address) = (objectDepth, false);
            }
            else
            {
                continue;
            }
            values ??= _origins.Analyze(controlFlow);
            var producer = values.Producer(index, stack.Length - depth);
            while (producer is { } duplicate && instructions[duplicate].Operation == CilOperation.Duplicate)
            {
                producer = values.Producer(duplicate, values.Producers[duplicate].Length - 1);
            }
            if (producer is { } load && blockOf[load] == blockOf[index] && Loaded(instructions[load]) is { } slot &&
                !excluded.Contains(slot) &&
                !(slot == (true, 0) && address == false && controlFlow.Graph.MethodBody.Method is { IsStatic: false }))
            {
                found.Add(new Access(index, slot, address));
            }
        }
        return found;
    }

    // The type a managed address slot points at, when its declared type says, it is closed and it is no pointer.
    private static CliTypeIdentity? Addressed(CilMethodBody body, Slot slot)
    {
        CliTypeIdentity? type;
        if (!slot.IsArgument)
        {
            type = slot.Index < body.LocalSignatureTypes.Length ? body.LocalSignatureTypes[slot.Index] : null;
        }
        else if (body.MethodInstance is not { } method)
        {
            type = null;
        }
        else if (!method.Definition.IsStatic && slot.Index == 0)
        {
            // A value type's instance method takes its value's address as this.
            return method.DeclaringType is { IsValueType: true, ContainsGenericParameters: false } declaring ? declaring : null;
        }
        else
        {
            var parameter = slot.Index - (method.Definition.IsStatic ? 0 : 1);
            type = parameter < method.Signature.ParameterSignatureTypes.Length ? method.Signature.ParameterSignatureTypes[parameter] : null;
        }
        while (type is { Shape: CliTypeShape.Modified, ElementType: { } unmodified }) type = unmodified;
        // A pointer is no type argument the mark can take.
        return type is
        {
            Shape: CliTypeShape.ManagedByReference,
            ElementType:
            {
                ContainsGenericParameters: false,
                Shape: not (CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer),
            } element,
        }
            ? element
            : null;
    }

    // The indices of each slot's stores, in order.
    private static Dictionary<Slot, List<int>> Stores(ImmutableArray<CilInstruction> instructions)
    {
        var stores = new Dictionary<Slot, List<int>>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (Stored(instructions[index]) is not { } slot) continue;
            if (!stores.TryGetValue(slot, out var at)) stores[slot] = at = [];
            at.Add(index);
        }
        return stores;
    }

    // The block of each instruction, by index.
    private static int[] BlockOf(ControlFlowGraph graph, Dictionary<int, int> indices)
    {
        var blockOf = new int[graph.MethodBody.Instructions.Length];
        foreach (var block in graph.Blocks)
        {
            var first = indices[block.StartOffset];
            Array.Fill(blockOf, block.Index, first, block.Instructions.Length);
        }
        return blockOf;
    }

    // The positions in the dominator tree's walk of the blocks that store each slot, sorted.
    private static Dictionary<Slot, int[]> StoreBlocks(DominatorTreeWalk walk, Dictionary<Slot, List<int>> stores, int[] blockOf) =>
        stores.ToDictionary(
            static entry => entry.Key,
            entry => entry.Value
                .Select(index => blockOf[index])
                .Where(walk.Covers)
                .Select(walk.Position)
                .Distinct()
                .Order()
                .ToArray());

    private static bool StoredIn(Dictionary<Slot, List<int>> stores, Slot slot, int head, int back)
    {
        if (!stores.TryGetValue(slot, out var at)) return false;
        var found = at.BinarySearch(head);
        if (found < 0) found = ~found;
        return found < at.Count && at[found] <= back;
    }

    private static int First(List<Access> accesses, int index)
    {
        var (low, high) = (0, accesses.Count);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (accesses[middle].Index < index) low = middle + 1;
            else high = middle;
        }
        return low;
    }

    private static int FirstTarget((int Target, int Source)[] branches, int target)
    {
        var (low, high) = (0, branches.Length);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (branches[middle].Target < target) low = middle + 1;
            else high = middle;
        }
        return low;
    }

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
}
