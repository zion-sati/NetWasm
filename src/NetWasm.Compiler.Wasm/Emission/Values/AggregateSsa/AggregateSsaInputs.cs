// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

// What the selected storages hold and where the method touches them.
internal sealed record AggregateSsaInputs(
    ImmutableArray<ManagedAggregateSsaLane> Lanes,
    ILookup<ManagedAggregateStorageId, ManagedAggregateSsaLane> LanesByStorage,
    ImmutableDictionary<int, ManagedAggregateLaneAccess> Accesses,
    ImmutableDictionary<int, ImmutableArray<ManagedAggregateMaterialization>> Materializations,
    ImmutableDictionary<int, ImmutableArray<ManagedAggregateSsaLane>> ReloadLanes);
