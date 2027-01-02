// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// The stores of cached slots whose array the same block accesses next, and those accesses, by instruction offset.
internal sealed record ArrayFirstAccesses(ImmutableHashSet<int> Stores, ImmutableHashSet<int> Accesses)
{
    public static ArrayFirstAccesses None { get; } = new([], []);
}
