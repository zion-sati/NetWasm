// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// Finds, for each loop, the arrays it accesses whose metadata was last read before a call that can run on the way into
// the loop, in the order of the loops.
internal interface IHeldArraySnapshotFinder
{
    ImmutableArray<ImmutableHashSet<ArrayReferenceSlot>> Find(
        StructuredMethod method, ImmutableHashSet<ArrayReferenceSlot> slots, ImmutableArray<ArrayReadingLoop> loops);
}
