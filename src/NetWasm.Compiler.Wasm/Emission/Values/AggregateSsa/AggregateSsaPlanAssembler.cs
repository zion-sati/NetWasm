// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal sealed class AggregateSsaPlanAssembler(
    IAggregateSsaEdgeCopyFinder copies,
    IAggregateSsaHeldStoreElider stores) : IAggregateSsaPlanAssembler
{
    private readonly IAggregateSsaEdgeCopyFinder _copies = copies ?? throw new ArgumentNullException(nameof(copies));
    private readonly IAggregateSsaHeldStoreElider _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    // Every value a dropped phi defined is replaced by the value it stood for.
    public ManagedAggregateSsaPlan Assemble(AggregateSsaAssemblyRequest request)
    {
        var replacements = request.Phis.Replacements;
        return new(
            request.Storages,
            request.Lanes,
            request.Values.InitialValues,
            [.. request.Values.Definitions
                .Where(definition => !replacements.ContainsKey(definition.Value))
                .OrderBy(definition => definition.Value.Id)],
            request.Uses.Accesses.ToImmutableDictionary(
                pair => pair.Key,
                pair => pair.Value with
                {
                    Reads = AggregateSsaLanes.Canonicalize(pair.Value.Reads, replacements),
                    Writes = AggregateSsaLanes.Canonicalize(pair.Value.Writes, replacements),
                }),
            request.Phis.Phis,
            _copies.Find(request.Phis),
            _stores.Elide(
                request.Graph,
                [.. request.Uses.Materializations.Select(materialization => materialization with
                {
                    Values = AggregateSsaLanes.Canonicalize(materialization.Values, replacements),
                    Reloads = AggregateSsaLanes.Canonicalize(materialization.Reloads, replacements),
                })],
                request.Uses.MaterializationBlocks,
                request.Phis.Phis),
            [.. request.RootDependencies.Where(dependency =>
                request.Storages.ContainsKey(dependency.Address.Storage))]);
    }
}
