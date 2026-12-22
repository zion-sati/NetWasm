// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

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
    IJumpEnteredLoopFinder loopFinder,
    IUntestableSlotFinder untestable,
    ICheckedSlotAccessFinder accessFinder,
    IUnprovenSlotAccessFilter unproven,
    ISlotStoreFinder storeFinder,
    ILoopSlotSelector selector,
    IInvariantSlotDescriber describer,
    IStoreBlockIndexer indexer,
    Arrays.ILoopElementRangePlanner? ranges,
    bool proves,
    int copyBudget) : ILoopInvariantSlotPlanner
{
    private readonly IJumpEnteredLoopFinder _loops = loopFinder ?? throw new ArgumentNullException(nameof(loopFinder));
    private readonly IUntestableSlotFinder _untestable = untestable ?? throw new ArgumentNullException(nameof(untestable));
    private readonly ICheckedSlotAccessFinder _accesses = accessFinder ?? throw new ArgumentNullException(nameof(accessFinder));
    private readonly IUnprovenSlotAccessFilter _unproven = unproven ?? throw new ArgumentNullException(nameof(unproven));
    private readonly ISlotStoreFinder _stores = storeFinder ?? throw new ArgumentNullException(nameof(storeFinder));
    private readonly ILoopSlotSelector _selector = selector ?? throw new ArgumentNullException(nameof(selector));
    private readonly IInvariantSlotDescriber _describer = describer ?? throw new ArgumentNullException(nameof(describer));
    private readonly IStoreBlockIndexer _indexer = indexer ?? throw new ArgumentNullException(nameof(indexer));

    public ImmutableArray<InvariantSlotLoop> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentOutOfRangeException.ThrowIfNegative(copyBudget);
        if (!proves && ranges is null) return [];
        var graph = controlFlow.Graph;
        var body = graph.MethodBody;
        var instructions = body.Instructions;
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        var loops = _loops.Find(instructions, indices, copyBudget);
        if (loops.Count == 0) return [];
        // The element accesses a test of their counter's range ahead of a loop would prove; their arrays join its slots.
        var elementRanges = ranges?.Plan(controlFlow,
            [.. loops.Select(static loop => new Arrays.CountedLoopSpan(loop.Head, loop.Condition, loop.Back, loop.Entries.Length == 0))]) ??
            ImmutableDictionary<int, Arrays.LoopElementRanges>.Empty;
        var blockOf = BlockOf(graph, indices);
        var excluded = _untestable.Find(body);
        var accesses = _accesses.Find(controlFlow, excluded, blockOf);
        if (accesses.Count == 0 && elementRanges.Count == 0) return [];
        // What the proofs already prove needs no test.
        _unproven.Filter(controlFlow, accesses);
        if (accesses.Count == 0 && elementRanges.Count == 0) return [];

        var stores = _stores.Find(instructions);
        StoreBlockIndex? storeIndex = null;
        StoreBlockIndex StoreBlocks() => storeIndex ??= _indexer.Index(graph, stores, blockOf);
        var planned = ImmutableArray.CreateBuilder<InvariantSlotLoop>();
        foreach (var loop in loops)
        {
            var chosen = _selector.Select(loop, accesses, stores, elementRanges.GetValueOrDefault(loop.Head), excluded);
            var tested = ImmutableArray.CreateBuilder<InvariantSlot>(chosen.Slots.Length);
            foreach (var slot in chosen.Slots)
            {
                if (_describer.Describe(body, slot, chosen.Addressed.Contains(slot), stores, StoreBlocks, blockOf[loop.Condition]) is { } test)
                {
                    tested.Add(test);
                }
            }
            if (tested.Count != 0)
            {
                planned.Add(new InvariantSlotLoop(loop.Head, loop.Condition, loop.Back, loop.Entries, tested.ToImmutable(), loop.Nested)
                {
                    Ranges = chosen.Ranges,
                });
            }
        }
        return planned.ToImmutable();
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
}
