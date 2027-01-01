// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// The stores of cached slots, by instruction offset, that leave reading the array's metadata to the null check of the loop
// right after them, and the slots each such loop reads it for, by its condition block.
internal sealed record ArrayLoopEntryReads(
    ImmutableHashSet<int> Stores, ImmutableDictionary<StructuredBlockId, ImmutableHashSet<ArrayReferenceSlot>> Loops)
{
    public static ArrayLoopEntryReads None { get; } = new([], []);
}
