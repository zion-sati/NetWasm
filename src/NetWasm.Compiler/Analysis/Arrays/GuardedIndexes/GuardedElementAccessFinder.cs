// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

// `array[index + c]` where index + lookahead < array.Length and index >= 0 hold (ArrayIndexBound), for a c from 0 to the
// lookahead: the sum stays below the length, so it does not wrap either. It proves the group of an unrolled loop, whose guard
// stops short of the length by the group's size less one, and the loop that runs the rest, from the instructions alone, so
// any pass may plan them again.
internal sealed class GuardedElementAccessFinder(IHeldSlotsReader slots, ISlotElementAccessReader reader, IArrayIndexBoundsAnalysis bounds)
    : IGuardedElementAccessFinder
{
    private readonly IHeldSlotsReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly ISlotElementAccessReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IArrayIndexBoundsAnalysis _bounds = bounds ?? throw new ArgumentNullException(nameof(bounds));

    public ImmutableArray<GuardedElementAccess> Find(ValidatedControlFlowGraph controlFlow, IReadOnlySet<int> proven)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(proven);
        var instructions = controlFlow.Graph.MethodBody.Instructions;
        var unproven = Enumerable.Range(0, instructions.Length)
            .Where(place => IsAccess(instructions[place].Operation) && !proven.Contains(instructions[place].Offset)).ToArray();
        if (unproven.Length == 0) return [];
        var slots = _slots.Read(controlFlow);
        var accesses = new Dictionary<int, SlotElementAccess>();
        foreach (var place in unproven)
        {
            if (_reader.Read(slots, place) is { } access) accesses.Add(instructions[place].Offset, access);
        }
        if (accesses.Count == 0) return [];
        var holding = _bounds.BoundsAt(controlFlow, accesses.Keys.ToHashSet());
        return [.. accesses
            .Where(access => holding[access.Key].Any(bound => bound.Array == access.Value.Array &&
                bound.Index == access.Value.Index && access.Value.ElementOffset <= bound.Lookahead))
            .Select(static access => new GuardedElementAccess(access.Key, access.Value.Index, access.Value.ElementOffset))];
    }

    private static bool IsAccess(CilOperation operation) => operation is
        CilOperation.LoadArrayElement or CilOperation.LoadArrayElementReference or CilOperation.LoadArrayElementAddress or
        CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference;
}
