// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal readonly record struct ArrayReferenceSlot(bool IsArgument, int Index)
{
    // The Wasm local that holds the slot's reference.
    public int Local(MethodEmissionContext context) =>
        IsArgument ? context.ArgumentLocal(Index) : checked(context.LocalBase + Index);
}

internal sealed record ArrayMetadataCachingPlan(
    ImmutableArray<ArrayReferenceSlot> Slots,
    ImmutableDictionary<int, ArrayReferenceSlot> Accesses)
{
    public static ArrayMetadataCachingPlan Empty { get; } = new([], []);

    // The rank of each slot holding an array of rank two or more; the others hold SZ arrays.
    public ImmutableDictionary<ArrayReferenceSlot, int> Ranks { get; init; } = [];

    // Arrays whose metadata each loop reads again on entry, keyed by its condition block.
    public ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>> LoopEntries { get; init; } = [];

    // Arrays each loop checks for null on entry, keyed by its condition block.
    public ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>> EntryNullChecks { get; init; } = [];

    // Accesses whose array a loop entry has already checked for null.
    public ImmutableHashSet<int> CheckedAccesses { get; init; } = [];
}
