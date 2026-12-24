// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;

internal interface IManagedAggregateBlockExitTransfer
{
    // Applies a block's exit to the stack its instructions left: records the roots a safepoint exit publishes, and
    // rejects whatever the values the successors do not take may address.
    void Apply(
        StructuredMethod method,
        StructuredBlockDefinition block,
        List<ManagedAggregateAddressOrigins> stack,
        ImmutableArray<ManagedAggregateAddressOrigins>.Builder locals,
        ManagedAggregateAnalysisSession session);
}
