// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// A snapshot held across a call goes to the engine's stack for the call and may stay there for a loop after it, which
// then loads the array's length and data address on every iteration, so the loop's entry reads them again. The loop
// doesn't store the slot, so the read gives what the snapshot already holds, whatever path led to the loop.
internal sealed class ArrayLoopEntrySnapshotPlanner(
    IHeldArraySnapshotFinder snapshots) : IArrayLoopEntrySnapshotPlanner
{
    private readonly IHeldArraySnapshotFinder _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));

    public ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>> Plan(
        StructuredMethod method, ArrayMetadataCachingPlan arrays)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(arrays);
        if (arrays.Slots.IsEmpty)
        {
            return [];
        }

        var loops = ReadingLoops(method, arrays);
        var entries = ImmutableDictionary.CreateBuilder<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>>();
        foreach (var (loop, held) in loops.Zip(_snapshots.Find(method, [.. arrays.Slots], loops)))
        {
            if (!held.IsEmpty)
            {
                entries[loop.Condition] = [.. held.OrderBy(slot => slot.IsArgument).ThenBy(slot => slot.Index)];
            }
        }
        return entries.ToImmutable();
    }

    private static ImmutableArray<ArrayReadingLoop> ReadingLoops(StructuredMethod method, ArrayMetadataCachingPlan arrays)
    {
        var loops = ImmutableArray.CreateBuilder<ArrayReadingLoop>();
        foreach (var loop in StructuredLoopRegions.Collect(method).Where(loop => loop.Enclosing.IsEmpty))
        {
            if (Condition(loop.Region) is not { } condition)
            {
                continue;
            }
            var slots = Accessed(loop.Blocks.SelectMany(block => method.Blocks[block].Instructions).ToArray(), arrays);
            if (!slots.IsEmpty)
            {
                loops.Add(new(condition, loop.Blocks, slots));
            }
        }
        return loops.ToImmutable();
    }

    // The arrays a loop accesses and doesn't store.
    private static ImmutableHashSet<ArrayReferenceSlot> Accessed(IReadOnlyList<CilInstruction> instructions, ArrayMetadataCachingPlan arrays)
    {
        var slots = ImmutableHashSet.CreateBuilder<ArrayReferenceSlot>();
        foreach (var instruction in instructions)
        {
            if (arrays.Accesses.TryGetValue(instruction.Offset, out var slot)) slots.Add(slot);
        }
        foreach (var instruction in instructions)
        {
            if (instruction.Operation is CilOperation.StoreLocal or CilOperation.StoreArgument)
            {
                slots.Remove(new(instruction.Operation == CilOperation.StoreArgument, CilOperandReader.GetIndex(instruction)));
            }
        }
        return slots.ToImmutable();
    }

    private static StructuredBlockId? Condition(StructuredRegion region) => region switch
    {
        StructuredLoop { Condition: { } condition } => condition.Block,
        StructuredPostTestLoop loop => loop.Condition.Block,
        _ => null,
    };
}
