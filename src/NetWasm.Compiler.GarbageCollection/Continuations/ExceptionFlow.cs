// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

// What routing a method's exceptions reads, each list indexed as its regions are, and the edges the routes write.
// Chains: for an origin offset, the regions whose try holds it, innermost first. CleanupChains: only their finally and
// fault regions, in the same order. CleanupEnds: the endfinally blocks that end each cleanup region. FilterBlocks: the
// blocks of each filter. Throwing: the blocks that may transfer control exceptionally.
internal sealed record ExceptionFlow(
    ControlFlowGraph Graph,
    ImmutableArray<CilExceptionRegion> Regions,
    IReadOnlyDictionary<int, int[]> Chains,
    IReadOnlyDictionary<int, int[]> CleanupChains,
    IReadOnlyList<IReadOnlyList<BasicBlock>> CleanupEnds,
    IReadOnlyList<IReadOnlyList<BasicBlock>> FilterBlocks,
    IReadOnlySet<int> Throwing,
    IReadOnlyDictionary<int, HashSet<StackStorageFlowEdge>> Normal,
    IReadOnlyDictionary<int, HashSet<StackStorageFlowEdge>> Exceptional);
