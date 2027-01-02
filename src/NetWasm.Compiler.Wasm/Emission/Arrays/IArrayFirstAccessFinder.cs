// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal interface IArrayFirstAccessFinder
{
    // The first accesses of the arrays that the method stores to the slots, where each follows its store within a block.
    ArrayFirstAccesses Find(StructuredMethod method, ImmutableHashSet<ArrayReferenceSlot> slots, ImmutableDictionary<int, ArrayReferenceSlot> accesses);
}
