// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// A block's stores to the locals that hold the objects, in order, and the instruction of each.
internal sealed record ObjectStores(ImmutableArray<int> Indices, ImmutableArray<ObjectStore> Stores)
{
    internal static ObjectStores None { get; } = new([], []);
}
