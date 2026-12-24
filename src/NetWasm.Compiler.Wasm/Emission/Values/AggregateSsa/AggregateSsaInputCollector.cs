// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal sealed class AggregateSsaInputCollector : IAggregateSsaInputCollector
{
    public AggregateSsaInputs Collect(
        ManagedAggregateValueAnalysis analysis,
        ImmutableDictionary<ManagedAggregateStorageId, ManagedAggregateStorage> storages)
    {
        var lanes = storages.Values
            .OrderBy(storage => storage.Id.Kind)
            .ThenBy(storage => storage.Id.Index)
            .SelectMany(storage => storage.Lanes.Select(lane => new ManagedAggregateSsaLane(storage.Id, lane.ByteOffset)))
            .ToImmutableArray();
        var lanesByStorage = lanes.ToLookup(lane => lane.Storage);
        var accesses = analysis.LaneAccesses.Values
            .Where(access => storages.ContainsKey(access.Address.Storage))
            .ToImmutableDictionary(access => access.InstructionOffset);
        var materializations = analysis.Materializations
            .Where(materialization => storages.ContainsKey(materialization.Storage))
            .ToImmutableArray();
        var materializationsByOffset = materializations
            .GroupBy(materialization => materialization.InstructionOffset)
            .ToImmutableDictionary(group => group.Key, group => group.ToImmutableArray());
        var reloadLanes = materializations
            .Where(materialization => materialization.ReloadAfter)
            .GroupBy(materialization => materialization.InstructionOffset)
            .ToImmutableDictionary(group => group.Key, group => group
                .SelectMany(materialization => lanesByStorage[materialization.Storage])
                .Distinct()
                .OrderBy(AggregateSsaLanes.Order)
                .ToImmutableArray());
        return new(lanes, lanesByStorage, accesses, materializationsByOffset, reloadLanes);
    }
}
