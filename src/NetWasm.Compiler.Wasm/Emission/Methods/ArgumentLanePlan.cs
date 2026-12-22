// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// Struct temporaries built field by field only to be passed whole to a call that takes them by their fields
// (the scalar replacer's whole load of a split local into an argument): `ldloca T; initobj`, then `ldloca T; <value>;
// stfld f` per field, then `ldloc T` as the argument and T's last use, all in one block, with nothing that could collect
// or take the lanes before the call. T lives in lanes of its own; the call pushes them.
internal sealed record ArgumentLanePlan(
    ImmutableDictionary<int, StructResultShape> Locals,
    ImmutableHashSet<int> Addresses,
    ImmutableDictionary<int, (int Local, int Lane)> Stores,
    ImmutableDictionary<int, int> Clears,
    ImmutableDictionary<int, int> WholeLoads,
    ImmutableDictionary<(int Call, int Argument), int> Arguments)
{
    public static ArgumentLanePlan Empty { get; } = new(ImmutableDictionary<int, StructResultShape>.Empty, [],
        ImmutableDictionary<int, (int, int)>.Empty, ImmutableDictionary<int, int>.Empty, ImmutableDictionary<int, int>.Empty,
        ImmutableDictionary<(int, int), int>.Empty);
}
