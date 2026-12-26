// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IRootValueElisionPlanner
{
    IReadOnlyDictionary<int, RootSlotSet> Plan(StructuredMethod method, MethodEmissionContext context);
}

// The facts are the values slots hold, by slot. A block's facts are never changed once its transfer returns them, so
// they are plain dictionaries; a transfer copies its entry's before it changes them.
internal sealed class RootValueElisionPlanner(IStructuredBlockPredecessorReader predecessors,
    IDeferredRootSelector deferredRoots) : IRootValueElisionPlanner
{
    private static readonly IReadOnlyDictionary<int, RootSource> Nothing = ImmutableDictionary<int, RootSource>.Empty;

    private readonly IStructuredBlockPredecessorReader _predecessors =
        predecessors ?? throw new ArgumentNullException(nameof(predecessors));
    private readonly IDeferredRootSelector _deferredRoots = deferredRoots ?? throw new ArgumentNullException(nameof(deferredRoots));

    // Whether two exits hold the same value in every slot.
    internal static bool HoldTheSameValues(
        IReadOnlyDictionary<int, RootSource> left, IReadOnlyDictionary<int, RootSource> right)
    {
        if (left.Count != right.Count) return false;
        foreach (var (slot, source) in left)
        {
            if (!right.TryGetValue(slot, out var other) || other != source) return false;
        }
        return true;
    }

    // The values both exits hold.
    internal static IReadOnlyDictionary<int, RootSource> Meet(
        IReadOnlyDictionary<int, RootSource> left, IReadOnlyDictionary<int, RootSource> right)
    {
        if (left.Count == 0 || right.Count == 0) return Nothing;
        var met = new Dictionary<int, RootSource>();
        foreach (var (slot, source) in left)
        {
            if (right.TryGetValue(slot, out var other) && other == source) met.Add(slot, source);
        }
        return met;
    }

    public IReadOnlyDictionary<int, RootSlotSet> Plan(StructuredMethod method, MethodEmissionContext context)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(context);
        var count = context.RootMap.SlotCount;
        var result = new Dictionary<int, RootSlotSet>();
        var skips = new List<int>();
        // A slot holding the same stable variable's value at the end of every ordinary predecessor
        // holds it at a block's entry. Nothing is known at the method's entry, at an opaque block's,
        // or anywhere when the root frame is entered inside a terminal arm.
        var entries = context.TerminalBranchValueFramePlacement is { Plan.DefersRootFrame: true }
            ? null
            : RootFactFlow.Solve<IReadOnlyDictionary<int, RootSource>>(method, _predecessors.Read(method), Nothing, Nothing,
                Meet, HoldTheSameValues, (block, published) => Transfer(block, published, record: false),
                context.LoopRoots.ByRegion.Count == 0 ? null : Entering);
        foreach (var (id, block) in method.Blocks)
            Transfer(block, entries?[id] ?? Nothing, record: true);
        return result;

        // A loop's slots hold what was written before it.
        IReadOnlyDictionary<int, RootSource> Entering(StructuredBlockId from, StructuredBlockId to, IReadOnlyDictionary<int, RootSource> published)
        {
            Dictionary<int, RootSource>? entered = null;
            foreach (var loop in context.LoopRoots.ByBlock[to])
            {
                if (loop.Blocks.Contains(from)) continue;
                entered ??= new(published);
                foreach (var root in loop.Roots) entered[root.Slot] = root.Source;
            }
            return entered ?? published;
        }

        IReadOnlyDictionary<int, RootSource> Transfer(
            StructuredBlockDefinition block, IReadOnlyDictionary<int, RootSource> entry, bool record)
        {
            var published = new Dictionary<int, RootSource>(entry);
            var instructions = block.Exit is StructuredTerminalExit terminal
                ? block.Instructions.Add(terminal.Instruction) : block.Instructions;
            for (var position = 0; position < instructions.Length; position++)
            {
                var instruction = instructions[position];
                if (context.ManagedAggregateValues.Plan.Accesses.ContainsKey(instruction.Offset))
                {
                    published.Clear();
                    continue;
                }
                if (context.RootMap.Safepoints.TryGetValue(instruction.Offset, out var point))
                {
                    skips.Clear();
                    var next = new Dictionary<int, RootSource>();
                    if (point.ConstructorCallRoots.IsEmpty)
                    {
                        // A root left unpublished leaves its slot null, holding no value.
                        context.RootClearElisions.TryGetValue((instruction.Offset, false), out var knownZero);
                        var deferred = _deferredRoots.Select(context.RootMap, point, knownZero);
                        foreach (var source in point.Roots)
                        {
                            if (!IsStable(source, context) || deferred.Contains(source)) continue;
                            var slot = context.RootMap.Slots[source];
                            if (published.TryGetValue(slot, out var previous) && previous == source)
                                skips.Add(slot);
                            next.Add(slot, source);
                        }
                    }
                    if (record)
                    {
                        var proof = RootSlotSet.Of(count, skips);
                        result[instruction.Offset] = result.TryGetValue(instruction.Offset, out var existing)
                            ? existing.Intersect(proof) : proof;
                    }
                    // An allocation that bumps its run inline publishes only when it
                    // calls the collector, so a slot keeps a known value afterwards
                    // only if it held that value before.
                    if (context.ConditionalAllocationRoots && instruction.Operation == CilOperation.NewObject)
                    {
                        foreach (var (slot, source) in next)
                        {
                            if (!published.TryGetValue(slot, out var before) || before != source) next.Remove(slot);
                        }
                    }
                    published = next;
                }
                RootSource? assigned = instruction.Operation switch
                {
                    CilOperation.StoreLocal => new(RootSourceKind.Local, CilOperandReader.GetIndex(instruction)),
                    CilOperation.StoreArgument => new(RootSourceKind.Argument, CilOperandReader.GetIndex(instruction)),
                    _ => null,
                };
                if (assigned is { } value && context.RootMap.Slots.TryGetValue(value, out var assignedSlot))
                    published.Remove(assignedSlot);
                if (published.Count == 0) continue;
                // An evaluation-stack value stays until the stack drops to its position. A dictionary's
                // enumeration survives removing the entry it is at.
                var kept = KeptStackPositions(method, instructions, position);
                foreach (var (slot, source) in published)
                {
                    if (source.Kind is RootSourceKind.EvaluationStack or RootSourceKind.ManagedAddressEvaluationStack &&
                        source.Index >= kept)
                        published.Remove(slot);
                }
            }
            return published.Count == 0 ? Nothing : published;
        }
    }

    // The evaluation-stack positions an instruction leaves holding the values they held before it. A CIL
    // instruction pushes at most one value, except dup, which pushes the value it pops back with a copy. So a
    // taller stack after it means only pushes (every earlier position kept); otherwise every position below the
    // height after it is kept, less the one it may have pushed into unless it pushes nothing (any store, an
    // element's or an object's included, pop, nop, initobj, a block copy or fill, or a call without a result). A block's last instruction is followed by another block's, so it is taken to
    // pop as much as a branch can (two). Without heights (an instruction no path reaches), nothing is kept.
    internal static int KeptStackPositions(StructuredMethod method, ImmutableArray<CilInstruction> instructions, int position)
    {
        var instruction = instructions[position];
        if (!method.InstructionEntryStacks.TryGetValue(instruction.Offset, out var before)) return 0;
        if (position + 1 >= instructions.Length ||
            !method.InstructionEntryStacks.TryGetValue(instructions[position + 1].Offset, out var after))
            return Math.Max(0, before.Length - 2);
        if (after.Length > before.Length) return before.Length;
        return Math.Max(0, PushesNothing(instruction) ? after.Length : after.Length - 1);
    }

    private static bool PushesNothing(CilInstruction instruction) => instruction.Operation switch
    {
        CilOperation.Call or CilOperation.CallVirtual => instruction.Operand is CilOperand.MethodInstance
        {
            Value.Signature.ReturnSignatureType.StackKind: CliValueKind.Void,
        },
        _ => CilStackEffects.Of(instruction) is { Pushes: 0 },
    };

    // A source whose published value stays current until a write the planner sees: an argument or a local
    // held in a Wasm local (written by starg and stloc), or an evaluation-stack value (written only by pushes to
    // its position). A local holding a byref is not one: the emitter rebinds some pointers outside stloc.
    internal static bool IsStable(RootSource source, MethodEmissionContext context) => !source.IsIndirect && source.Kind switch
    {
        RootSourceKind.EvaluationStack or RootSourceKind.ManagedAddressEvaluationStack => true,
        RootSourceKind.Argument or RootSourceKind.Local =>
            !context.AuthoritativeRootSlots.ContainsKey(source) &&
            !context.FilterEnvironment.Captures.ContainsKey(new(source.Kind == RootSourceKind.Argument, source.Index)) &&
            (source.Kind == RootSourceKind.Argument
                ? !context.ValueLayout.ArgumentOffsets.ContainsKey(source.Index)
                : !context.ValueLayout.SpilledScalarLocals.Contains(source.Index)),
        _ => false,
    };
}
