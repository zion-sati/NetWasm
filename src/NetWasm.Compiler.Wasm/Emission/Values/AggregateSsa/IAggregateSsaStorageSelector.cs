// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal interface IAggregateSsaStorageSelector
{
    ImmutableDictionary<ManagedAggregateStorageId, ManagedAggregateStorage> Select(
        ManagedAggregateValueAnalysis analysis,
        ImmutableDictionary<int, StructuredBlockId> blockByInstruction,
        bool requireRead);
}
