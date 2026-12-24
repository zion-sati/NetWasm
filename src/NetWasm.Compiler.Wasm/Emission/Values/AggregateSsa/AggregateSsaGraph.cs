// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

// The reachable blocks of a method and the edges between them.
internal sealed record AggregateSsaGraph(
    StructuredBlockId Entry,
    ImmutableDictionary<StructuredBlockId, StructuredBlockDefinition> Blocks,
    ImmutableDictionary<int, StructuredBlockId> BlockByInstruction,
    ImmutableDictionary<StructuredBlockId, ImmutableArray<StructuredBlockId>> Successors,
    ImmutableDictionary<StructuredBlockId, ImmutableArray<StructuredBlockId>> Predecessors);
