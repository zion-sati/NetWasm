// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// The ordinary control-flow edges into each block, for facts that hold on every path into it. A
// block is opaque when control can reach it some other way: an exception handler or filter entry,
// a leave target (a finally may run on the way), an exception group's continuation join, or a
// block no ordinary edge reaches. Nothing is known at an opaque block's entry, nor at the method's.
internal sealed record StructuredBlockPredecessors(
    IReadOnlyDictionary<StructuredBlockId, ImmutableArray<StructuredBlockId>> Predecessors,
    IReadOnlySet<StructuredBlockId> Opaque);

internal interface IStructuredBlockPredecessorReader
{
    StructuredBlockPredecessors Read(StructuredMethod method);
}

internal sealed class StructuredBlockPredecessorReader : IStructuredBlockPredecessorReader
{
    public StructuredBlockPredecessors Read(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var predecessors = method.Blocks.Keys.ToDictionary(block => block, _ => new List<StructuredBlockId>());
        var opaque = new HashSet<StructuredBlockId> { method.EntryBlock };
        foreach (var (id, block) in method.Blocks)
        {
            switch (block.Exit)
            {
                case StructuredFallthroughExit { Target: { } target }:
                    Add(target, id);
                    break;
                case StructuredBranchExit branch:
                    Add(branch.Target, id);
                    break;
                case StructuredConditionalExit conditional:
                    // A block has one exit, so a predecessor repeats only where both arms go to one block.
                    Add(conditional.WhenTaken, id);
                    if (conditional.WhenNotTaken != conditional.WhenTaken) Add(conditional.WhenNotTaken, id);
                    break;
                case StructuredLeaveExit leave:
                    opaque.Add(leave.Target);
                    break;
            }
        }
        foreach (var group in method.ExceptionGroups.Values)
        {
            foreach (var clause in group.Clauses)
            {
                opaque.Add(clause.HandlerBlock);
                if (clause.FilterBlock is { } filter) opaque.Add(filter);
            }
            foreach (var continuation in group.NormalContinuations) opaque.Add(continuation.Target);
            if (group.ContinuationJoinBlock is { } join) opaque.Add(join);
        }
        foreach (var (id, incoming) in predecessors)
        {
            if (incoming.Count == 0) opaque.Add(id);
        }
        // The collections built here are the answer, read only: copying them into immutable trees allocated about
        // 1.8 GB over the issue-253 SampleApp's emission, and the solvers look blocks up in them for every block they
        // take. Without removals, the dictionary enumerates in the method's block order.
        var arrays = new Dictionary<StructuredBlockId, ImmutableArray<StructuredBlockId>>(predecessors.Count);
        foreach (var (id, incoming) in predecessors) arrays.Add(id, [.. incoming]);
        return new(arrays, opaque);

        void Add(StructuredBlockId target, StructuredBlockId source)
        {
            // An edge to a block outside the method's definitions is not followed.
            if (predecessors.TryGetValue(target, out var incoming)) incoming.Add(source);
            else opaque.Add(target);
        }
    }
}
