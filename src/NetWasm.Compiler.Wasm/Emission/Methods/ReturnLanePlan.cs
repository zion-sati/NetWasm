// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// What a method returns from the return shape's lanes: a returned local kept in them (ReturnedLaneFinder), or the result of
// the call before the ret (ReturnedCallFinder), which only Returns names.
internal sealed record ReturnLanePlan(ImmutableHashSet<int> Locals, ImmutableHashSet<int> WholeLoads,
    ImmutableHashSet<int> Returns, StructResultShape Shape,
    ImmutableHashSet<int> Addresses, ImmutableDictionary<int, int> Stores, ImmutableDictionary<int, int> Loads,
    ImmutableHashSet<int> Clears)
{
    public static ReturnLanePlan Empty(StructResultShape shape) => new([], [], [], shape, [],
        ImmutableDictionary<int, int>.Empty, ImmutableDictionary<int, int>.Empty, []);

    public ReturnLanePlan WithReturns(IEnumerable<int> returns) => this with { Returns = Returns.Union(returns) };
}
