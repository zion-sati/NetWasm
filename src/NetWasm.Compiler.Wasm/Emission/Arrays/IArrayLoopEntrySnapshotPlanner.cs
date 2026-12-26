// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal interface IArrayLoopEntrySnapshotPlanner
{
    // The slots whose metadata each outermost loop reads again on entry, by the loop's condition block.
    ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>> Plan(
        StructuredMethod method, ArrayMetadataCachingPlan arrays);
}
