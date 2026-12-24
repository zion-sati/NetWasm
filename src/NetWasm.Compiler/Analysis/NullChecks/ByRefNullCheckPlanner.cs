// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks;

// Reading or writing through a managed address throws NullReferenceException where the address is 0, as on Mono AOT,
// so the emitters check each address an instruction dereferences unless this proves it non-null. The address of a
// local, argument, static, array element or field is never null (ldelema, ldflda and unbox check their own object or
// address), nor is Unsafe's retyping of such an address, nor the data reference of an array; an offset from one can be
// 0, so offsetting proves nothing, except within a static's initial data (a table a port reads by a masked index): an
// address no further into the data than its last byte is no more 0 than the data's own. A local or argument whose
// address an instruction dereferenced holds a non-null one afterwards: in that block until stored, and in the blocks that
// block strictly dominates when every store of it is of a non-null address; so does a slot such a store wrote in a block
// that strictly dominates the access's own. An argument no caller passes null (CilMethodBody.NonNullArguments, which the
// program's constant argument reducer records) holds one where the method starts, as if its first block had dereferenced
// it there when no branch enters that block, and everywhere, handlers included, when the method never stores it. Only
// stores and taken addresses in reachable blocks count: a twinned loop's original, left in the body until the
// unreachable code is erased, never runs. A slot whose address the method takes can change without a store instruction,
// so it is not followed. A handler or filter begins where control arrives from
// wherever its protected block throws, so the dominance that carries a block's proofs to others roots each of their
// first blocks: nothing the protected block proved reaches into a handler, and a block reached from both gets only what
// both paths proved. A handler enters only at a block's start, and a handler's entry has none of the values its
// protected block's blocks left on the stack.
//
// An access that read or wrote an address's bytes without throwing or trapping shows the address was in the linear
// memory, so an address of the same slots at most 64 KiB above it is not 0 (AddressWitnesses): Fill's and IndexOf's
// unrolled Unsafe.Add(ref r, i + k) after the first. Addresses are followed as linear values of unexposed slots
// (LinearValue), through the block and into the blocks only it enters; a store of the slot plus a constant, as a loop's
// counter takes, moves what was reached to the slot's new value.
//
// Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(array), index) is the address of an element where the index is
// below the array's length (IArrayIndexBoundsAnalysis), both read from slots: it then lies within the array's elements,
// which a non-null object holds, so it is neither 0 nor past the top of the address space. Unsafe.Add must step by the
// data reference's own element type, as an array of T holds elements of T's size; the reference is followed only as the
// data reference pushes it, not through a store or Unsafe's retyping.
internal sealed class ByRefNullCheckPlanner(
    IByRefMethodFactsReader facts,
    IByRefBlockEntryReader entries,
    IByRefBlockPlanner blocks,
    IDominatedAccessFinder dominated,
    INonNullSlotRecorder nonNullSlots) : IByRefNullCheckPlanner
{
    private readonly IByRefMethodFactsReader _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly IByRefBlockEntryReader _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IByRefBlockPlanner _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
    private readonly IDominatedAccessFinder _dominated = dominated ?? throw new ArgumentNullException(nameof(dominated));
    private readonly INonNullSlotRecorder _nonNullSlots = nonNullSlots ?? throw new ArgumentNullException(nameof(nonNullSlots));

    public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var graph = controlFlow.Graph;
        var planned = graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index)).ToArray();
        var facts = _facts.Read(controlFlow, planned);
        var evidence = new ByRefEvidence();
        var exits = new Dictionary<int, ByRefBlockExit>();
        foreach (var block in planned)
        {
            var state = _entries.Read(controlFlow, block, exits);
            if (block.Index == graph.Entry.Index && graph.Predecessors[block.Index].IsEmpty)
            {
                // At the method's start, where no branch enters, each argument no caller passes null holds what its
                // callers passed: the block starts as if it had dereferenced each.
                foreach (var argument in facts.NonNullArguments)
                {
                    state.Dereferenced.Add((true, argument));
                    _nonNullSlots.Record((true, argument), block.Index, evidence);
                }
            }
            _blocks.Plan(controlFlow, block, state, facts, evidence);
            exits[block.Index] = new(state.Stack, state.Witnesses, state.Values);
        }
        return [.. evidence.Proven, .. _dominated.Find(graph, facts, evidence)];
    }
}
