// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

// What each access reads and writes, and what each materialization stores, by block.
internal sealed record AggregateSsaUses(
    ImmutableDictionary<int, ManagedAggregateSsaAccess> Accesses,
    ImmutableArray<ManagedAggregateSsaMaterialization> Materializations,
    ImmutableArray<StructuredBlockId> MaterializationBlocks);
