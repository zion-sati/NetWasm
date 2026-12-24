// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// A returned local kept in the return shape's lanes (ReturnedLaneFinder).
internal sealed record ReturnLanePlan(ImmutableHashSet<int> Locals, ImmutableHashSet<int> WholeLoads,
    ImmutableHashSet<int> Returns, StructResultShape Shape,
    ImmutableHashSet<int> Addresses, ImmutableDictionary<int, int> Stores, ImmutableDictionary<int, int> Loads,
    ImmutableHashSet<int> Clears);
