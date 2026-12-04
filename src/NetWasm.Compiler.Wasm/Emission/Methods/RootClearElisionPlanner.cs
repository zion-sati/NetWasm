// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IRootClearElisionPlanner
{
    IReadOnlyDictionary<(int Offset, bool ConstructorCall), RootSlotSet> Plan(
        StructuredMethod method, MethodEmissionContext context);
}

internal sealed class RootClearElisionPlanner(IStructuredBlockPredecessorReader predecessors) : IRootClearElisionPlanner
{
    private readonly IStructuredBlockPredecessorReader _predecessors =
        predecessors ?? throw new ArgumentNullException(nameof(predecessors));

    public IReadOnlyDictionary<(int Offset, bool ConstructorCall), RootSlotSet> Plan(
        StructuredMethod method, MethodEmissionContext context)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(context);
        var roots = context.RootMap;
        if (roots.SlotCount == 0) return ImmutableDictionary<(int Offset, bool ConstructorCall), RootSlotSet>.Empty;
        var recorded = new Dictionary<(int Offset, bool ConstructorCall), RootSlotSet>();
        var count = roots.SlotCount;
        var all = RootSlotSet.All(count);
        var none = RootSlotSet.None(count);
        // A slot zero at the end of every ordinary predecessor is zero at a block's entry. A root
        // frame starts with whatever earlier frames left unless the method zeroes it on entry, so
        // nothing is known at the method's entry otherwise, at an opaque block's, or anywhere when
        // the frame is entered inside a terminal arm. A zeroed frame's entry still writes each
        // authoritative argument into its slot.
        var entry = context.RootFrameStartsZeroed
            ? all.Except(RootSlotSet.Of(count, context.AuthoritativeRootSlots
                .Where(pair => pair.Key.Kind != RootSourceKind.Local).Select(pair => pair.Value)))
            : none;
        var entries = context.TerminalBranchValueFramePlacement is { Plan.DefersRootFrame: true }
            ? null
            : RootFactFlow.Solve(method, _predecessors.Read(method), none, entry,
                (left, right) => left.Intersect(right), (left, right) => left.SetEquals(right),
                (block, zero) => Transfer(block, zero, record: false));
        foreach (var (id, block) in method.Blocks)
            Transfer(block, entries?[id] ?? none, record: true);
        return recorded;

        RootSlotSet Transfer(StructuredBlockDefinition block, RootSlotSet zero, bool record)
        {
            var instructions = block.Exit is StructuredTerminalExit terminal
                ? block.Instructions.Add(terminal.Instruction) : block.Instructions;
            foreach (var instruction in instructions)
            {
                // This path bypasses the ordinary instruction dispatcher.
                if (context.ManagedAggregateValues.Plan.Accesses.ContainsKey(instruction.Offset)) continue;
                if (roots.Safepoints.TryGetValue(instruction.Offset, out var point))
                {
                    // A deferrable root whose slot holds null is left unpublished, so its slot stays null.
                    var deferred = DeferredRoots.Of(roots, point, zero);
                    var normalLive = RootSlotSet.Of(count, point.Roots.Where(source => !deferred.Contains(source))
                        .Select(source => roots.Slots[source]));
                    var constructorLive = RootSlotSet.Of(count, point.ConstructorCallRoots.Select(source => roots.Slots[source]));
                    // A repeated publication inside the same instruction may
                    // follow either phase. Never assume its active slots stayed zero.
                    var inactive = all.Except(normalLive).Except(constructorLive);
                    if (record) Record((instruction.Offset, false), zero.Intersect(inactive));
                    // An allocation that bumps its run inline publishes only when it
                    // calls the collector: a slot is zero afterwards only if it was
                    // before. The constructor call's publication runs either way.
                    var conditional = context.ConditionalAllocationRoots &&
                        instruction.Operation == CilOperation.NewObject;
                    if (record && !point.ConstructorCallRoots.IsEmpty)
                        Record((instruction.Offset, true), conditional ? zero.Intersect(inactive) : inactive);
                    zero = conditional && point.ConstructorCallRoots.IsEmpty ? zero.Intersect(inactive) : inactive;
                }
                RootSource? assigned = instruction.Operation switch
                {
                    CilOperation.StoreLocal => new(RootSourceKind.Local, CilOperandReader.GetIndex(instruction)),
                    CilOperation.StoreArgument => new(RootSourceKind.Argument, CilOperandReader.GetIndex(instruction)),
                    _ => null,
                };
                if (assigned is { } source && context.AuthoritativeRootSlots.TryGetValue(source, out var slot))
                    zero = zero.Remove(slot);
                // A stored byref argument's slot is written too.
                if (assigned is { Kind: RootSourceKind.Argument } argument && context.AuthoritativeRootSlots.TryGetValue(
                        argument with { Kind = RootSourceKind.ManagedAddressArgument }, out var byrefSlot))
                    zero = zero.Remove(byrefSlot);
            }
            return zero;
        }

        void Record((int Offset, bool ConstructorCall) site, RootSlotSet slots) =>
            recorded[site] = recorded.TryGetValue(site, out var existing) ? existing.Intersect(slots) : slots;
    }
}
