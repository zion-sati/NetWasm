// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// A filter runs from its offset up to its handler, which follows it: an end of the filter goes on to the handler.
internal sealed class FilterEndEdgeFinder : IFlowEdgeFinder
{
    public IReadOnlyList<(int Source, int Target)> Find(CilMethodBody body, IReadOnlyDictionary<int, int> positions)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(positions);
        var edges = new List<(int Source, int Target)>();
        foreach (var region in body.ExceptionRegions)
        {
            if (region.FilterOffset is not { } filter ||
                !positions.TryGetValue(filter, out var first) ||
                !positions.TryGetValue(region.HandlerOffset, out var handler))
            {
                continue;
            }
            for (var position = first; position < handler; position++)
            {
                if (body.Instructions[position].Operation == CilOperation.EndFilter) edges.Add((position, handler));
            }
        }
        return edges;
    }
}
