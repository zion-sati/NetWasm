// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal interface IArrayLoopEntryReadFinder
{
    // The stores that the null check of a loop's entry follows, given the slots each loop checks by its condition block, for the slots
    // that hold SZ arrays.
    ArrayLoopEntryReads Find(
        StructuredMethod method,
        ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>> checks,
        ImmutableHashSet<ArrayReferenceSlot> slots,
        ImmutableDictionary<int, ArrayReferenceSlot> accesses);
}
