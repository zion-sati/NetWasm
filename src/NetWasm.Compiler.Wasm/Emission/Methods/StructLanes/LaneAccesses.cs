// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

// What a block does with a struct local kept in lanes: the instructions that push an address of the local or of a struct field
// inside it, its field stores and loads with the lane of each, and its clears, all by offset.
internal sealed record LaneAccesses(ImmutableArray<int> Addresses, ImmutableDictionary<int, int> Stores,
    ImmutableDictionary<int, int> Loads, ImmutableArray<int> Clears);
