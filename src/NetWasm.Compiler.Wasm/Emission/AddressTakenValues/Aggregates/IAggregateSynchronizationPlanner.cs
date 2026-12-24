// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;

internal interface IAggregateSynchronizationPlanner
{
    // Which promoted locals each call must find written in memory, and which it must read back after it.
    ImmutableDictionary<int, AddressTakenAggregateCallSynchronization> Plan(
        StructuredMethod method,
        ImmutableHashSet<int> promotedLocals,
        ImmutableDictionary<int, AddressTakenAggregateProjection> projections,
        IReadOnlyDictionary<int, PendingCallSynchronization> callEffects);
}
