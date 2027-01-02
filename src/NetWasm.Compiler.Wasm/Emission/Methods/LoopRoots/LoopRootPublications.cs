// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;

// A method's loops that write root slots before they begin, by the loop and by each block inside it, so that asking about
// each loop or edge of a method with many loops does not look at them all.
internal sealed class LoopRootPublications(ImmutableArray<LoopRootPublication> loops)
{
    public static LoopRootPublications Empty { get; } = new([]);

    public IReadOnlyDictionary<StructuredRegion, LoopRootPublication> ByRegion { get; } =
        loops.ToDictionary<LoopRootPublication, StructuredRegion>(static loop => loop.Region, ReferenceEqualityComparer.Instance);

    public ILookup<StructuredBlockId, LoopRootPublication> ByBlock { get; } =
        loops.SelectMany(static loop => loop.Blocks.Select(block => (Block: block, Loop: loop)))
            .ToLookup(static inside => inside.Block, static inside => inside.Loop);
}
