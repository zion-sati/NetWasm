// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;

// A value on the stack that is a promoted parameter's address, or the address of one of its fields.
internal sealed record ByRefOrigin(int ParameterIndex, ManagedByRefAggregateProjection? Projection);

// What scanning a method's blocks for the addresses of its aggregate parameters has found so far.
internal sealed class ByRefOriginScan(Dictionary<int, ManagedByRefAggregateParameterPlan> candidates)
{
    public Dictionary<int, ManagedByRefAggregateParameterPlan> Candidates { get; } =
        candidates ?? throw new ArgumentNullException(nameof(candidates));

    public HashSet<int> Rejected { get; } = [];

    // The accesses of the parameters' lanes, by instruction offset.
    public Dictionary<int, ManagedByRefAggregateProjection> Projections { get; } = [];
}
