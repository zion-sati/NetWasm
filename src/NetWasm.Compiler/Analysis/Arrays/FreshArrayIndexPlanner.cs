// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

// An array initializer or a collection expression stores each element of an array it has just allocated with a
// constant length, at a constant index: the array is not null, and the index is below the length, which an array keeps
// for life. Within a block, a stack slot holds such an array until it is consumed, and a local until it is stored again;
// a local whose address the method takes is not followed. Values an instruction leaves below its operands are kept
// across it: a call pops its arguments and pushes at most its result.
internal sealed class FreshArrayIndexPlanner(
    IAddressTakenLocalFinder addressTaken,
    IFreshArrayStackReconciler reconciler,
    IFreshArrayAccessChecker accesses,
    IFreshArrayInstructionTracker tracker) : IArrayBoundsCheckEliminationPlanner
{
    private readonly IAddressTakenLocalFinder _addressTaken =
        addressTaken ?? throw new ArgumentNullException(nameof(addressTaken));
    private readonly IFreshArrayStackReconciler _reconciler = reconciler ?? throw new ArgumentNullException(nameof(reconciler));
    private readonly IFreshArrayAccessChecker _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IFreshArrayInstructionTracker _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));

    public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var graph = controlFlow.Graph;
        var exposed = _addressTaken.Find(graph.MethodBody);
        var proven = ImmutableHashSet.CreateBuilder<int>();
        var slots = new List<FreshArrayFact>();
        var locals = new Dictionary<int, int>();
        foreach (var block in graph.Blocks)
        {
            slots.Clear();
            locals.Clear();
            var unknownEffect = false;
            foreach (var instruction in block.Instructions)
            {
                // A block the method never reaches has no entry stacks.
                if (!controlFlow.InstructionEntryStacks.TryGetValue(instruction.Offset, out var stack)) break;
                _reconciler.Reconcile(slots, stack.Length, unknownEffect);
                if (_accesses.IsInBounds(instruction, slots)) proven.Add(instruction.Offset);
                unknownEffect = !_tracker.Track(instruction, slots, locals, exposed);
            }
        }
        return proven.ToImmutable();
    }
}
