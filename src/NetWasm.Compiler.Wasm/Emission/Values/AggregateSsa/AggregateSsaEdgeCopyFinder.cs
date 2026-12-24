// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal sealed class AggregateSsaEdgeCopyFinder : IAggregateSsaEdgeCopyFinder
{
    public ImmutableArray<ManagedAggregateSsaEdgeCopy> Find(AggregateSsaPhis phis) =>
        [.. phis.Phis
            .SelectMany(phi => phi.Incoming.Select(incoming => new ManagedAggregateSsaEdgeCopy(
                incoming.Key,
                phi.Block,
                phi.Lane,
                AggregateSsaLanes.Resolve(incoming.Value, phis.Replacements),
                phi.Result)))
            .Where(copy => copy.Source != copy.Destination)
            .OrderBy(copy => copy.From.Value)
            .ThenBy(copy => copy.To.Value)
            .ThenBy(copy => AggregateSsaLanes.Order(copy.Lane))];
}
