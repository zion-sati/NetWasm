// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// A loop outside every other loop, by its condition's block, with its blocks and the cached arrays it accesses.
internal sealed record ArrayReadingLoop(
    StructuredBlockId Condition,
    ImmutableHashSet<StructuredBlockId> Blocks,
    ImmutableHashSet<ArrayReferenceSlot> Slots);
