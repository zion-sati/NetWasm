// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

internal interface IAggregateStorageSlotSelector
{
    // The lanes that make an aggregate's field accesses and call synchronizations cheapest.
    ImmutableArray<AddressTakenAggregateStorageSlot> Select(
        int size,
        IEnumerable<KeyValuePair<int, AddressTakenAggregateProjection>> projections,
        Dictionary<int, CilOperation> operations,
        int synchronizationTouches);
}
