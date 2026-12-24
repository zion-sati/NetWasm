// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal interface IAggregateSsaLivenessFinder
{
    // The lanes each block reads before it writes them, on any path from its start.
    IReadOnlyDictionary<StructuredBlockId, ImmutableHashSet<ManagedAggregateSsaLane>> Find(
        AggregateSsaGraph graph,
        AggregateSsaInputs inputs);
}
