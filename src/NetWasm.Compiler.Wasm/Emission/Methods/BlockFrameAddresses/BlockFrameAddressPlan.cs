// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;

// The locals whose frame address is computed at the start of the one block that uses it, instead of at the method's entry.
internal sealed record BlockFrameAddressPlan(
    ImmutableDictionary<StructuredBlockId, ImmutableArray<int>> LocalsByBlock,
    ImmutableHashSet<int> Locals)
{
    public static BlockFrameAddressPlan Empty { get; } = new([], []);
}
