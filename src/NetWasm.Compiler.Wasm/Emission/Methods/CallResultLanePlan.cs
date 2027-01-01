// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// Calls whose value-type result, returned in results, stays in the shape's scratch locals (lanes): the call
// stores it into a local only read field by field right after, in the same block, before any other call; or the next
// instruction stores it whole (WholeStores, by the store's offset; CallResultStoreFinder) or returns it
// (ReturnedCallFinder).
internal sealed record CallResultLanePlan(
    ImmutableDictionary<int, StructResultShape> Calls,
    ImmutableHashSet<int> Stores,
    ImmutableHashSet<int> Addresses,
    ImmutableDictionary<int, (StructResultShape Shape, int Lane)> Loads,
    ImmutableHashSet<int> Locals)
{
    public static CallResultLanePlan Empty { get; } = new([], [], [], ImmutableDictionary<int, (StructResultShape, int)>.Empty, []);

    public ImmutableDictionary<int, StructResultShape> WholeStores { get; init; } = ImmutableDictionary<int, StructResultShape>.Empty;

    // This plan with calls of one shape whose results stay in its lanes.
    public CallResultLanePlan WithCalls(IEnumerable<int> calls, StructResultShape shape) =>
        this with { Calls = Calls.SetItems(calls.Select(call => KeyValuePair.Create(call, shape))) };

    // This plan with the calls whose results the next instruction stores whole (each store's offset, the call's just
    // before it in its block).
    public CallResultLanePlan WithWholeStores(ImmutableDictionary<int, (int Call, StructResultShape Shape)> stores) =>
        stores.IsEmpty ? this : this with
        {
            Calls = Calls.SetItems(stores.Values.Select(static store => KeyValuePair.Create(store.Call, store.Shape))),
            WholeStores = WholeStores.SetItems(stores.Select(static store => KeyValuePair.Create(store.Key, store.Value.Shape))),
        };
}
