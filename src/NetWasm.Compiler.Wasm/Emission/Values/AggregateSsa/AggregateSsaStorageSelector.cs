// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal sealed class AggregateSsaStorageSelector : IAggregateSsaStorageSelector
{
    public ImmutableDictionary<ManagedAggregateStorageId, ManagedAggregateStorage> Select(
        ManagedAggregateValueAnalysis analysis,
        ImmutableDictionary<int, StructuredBlockId> blockByInstruction,
        bool requireRead)
    {
        var accessesByStorage = analysis.LaneAccesses.Values.ToLookup(access => access.Address.Storage);
        var materializationsByStorage = analysis.Materializations.ToLookup(materialization => materialization.Storage);
        var selected = ImmutableDictionary.CreateBuilder<ManagedAggregateStorageId, ManagedAggregateStorage>();
        foreach ((var id, var storage) in analysis.Storages)
        {
            var accesses = accessesByStorage[id];
            var materializations = materializationsByStorage[id];
            // Lanes pay off only when a read takes its value from one; a
            // storage that is only written still stores every lane at its
            // materializations. The References level, which also promotes
            // initobj, requires a read.
            if ((!accesses.Any(access => access.Writes) &&
                 !materializations.Any(materialization => materialization.ReloadAfter)) ||
                requireRead && accesses.All(access => access.Writes) ||
                accesses.Any(access => !IsSupported(access)) ||
                materializations.Any(materialization =>
                    !blockByInstruction.ContainsKey(materialization.InstructionOffset)))
            {
                continue;
            }
            selected.Add(id, storage);
        }
        return selected.ToImmutable();
    }

    // Integer accesses span 4-byte lanes; a reference or byref access is its
    // own lane, and initobj clears every lane.
    private static bool IsSupported(ManagedAggregateLaneAccess access) =>
        access.LaneOffsets.IsDefaultOrEmpty
            ? access.Address.ByteOffset % sizeof(int) == 0 &&
                access.Size is sizeof(int) or sizeof(long) &&
                access.StackKind is CliValueKind.I4 or CliValueKind.I8
            : access.StackKind is CliValueKind.ManagedAddress or CliValueKind.ManagedReference or CliValueKind.ValueType;
}
