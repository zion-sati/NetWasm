// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal sealed class AggregateSsaPhiDrafter : IAggregateSsaPhiDrafter
{
    public ImmutableArray<ManagedAggregateSsaPhi> Draft(
        AggregateSsaGraph graph,
        AggregateSsaValues values,
        ImmutableDictionary<StructuredBlockId, ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>> exitStates) =>
        [.. values.PhiValues
            .OrderBy(pair => pair.Key.Block.Value)
            .ThenBy(pair => AggregateSsaLanes.Order(pair.Key.Lane))
            .Select(pair => new ManagedAggregateSsaPhi(
                pair.Key.Block,
                pair.Key.Lane,
                pair.Value,
                graph.Predecessors[pair.Key.Block]
                    .OrderBy(block => block.Value)
                    .ToImmutableDictionary(
                        predecessor => predecessor,
                        predecessor => exitStates[predecessor][pair.Key.Lane])))];
}
