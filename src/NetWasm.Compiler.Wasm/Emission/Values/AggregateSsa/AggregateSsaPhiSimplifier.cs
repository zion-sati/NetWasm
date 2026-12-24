// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

internal sealed class AggregateSsaPhiSimplifier : IAggregateSsaPhiSimplifier
{
    public AggregateSsaPhis Simplify(ImmutableArray<ManagedAggregateSsaPhi> drafts)
    {
        var replacements = TrivialPhis(drafts);
        return new(
            [.. drafts
                .Where(phi => !replacements.ContainsKey(phi.Result))
                .Select(phi => phi with
                {
                    Incoming = phi.Incoming.ToImmutableDictionary(
                        pair => pair.Key,
                        pair => AggregateSsaLanes.Resolve(pair.Value, replacements)),
                })],
            replacements);
    }

    // A phi whose inputs are all one value, or itself, is that value.
    private static Dictionary<ManagedAggregateSsaValue, ManagedAggregateSsaValue> TrivialPhis(
        ImmutableArray<ManagedAggregateSsaPhi> phis)
    {
        var replacements = new Dictionary<ManagedAggregateSsaValue, ManagedAggregateSsaValue>();
        var changed = true;
        while (changed)
        {
            changed = false;
            foreach (var phi in phis)
            {
                if (replacements.ContainsKey(phi.Result))
                {
                    continue;
                }
                var incoming = phi.Incoming.Values
                    .Select(value => AggregateSsaLanes.Resolve(value, replacements))
                    .Where(value => value != phi.Result)
                    .Distinct()
                    .Take(2)
                    .ToArray();
                if (incoming.Length == 1)
                {
                    replacements.Add(phi.Result, incoming[0]);
                    changed = true;
                }
            }
        }
        return replacements;
    }
}
