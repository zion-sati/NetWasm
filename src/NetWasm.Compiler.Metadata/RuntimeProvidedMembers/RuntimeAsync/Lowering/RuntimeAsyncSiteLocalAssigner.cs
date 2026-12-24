// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncSiteLocalAssigner : IRuntimeAsyncSiteLocalAssigner
{
    // A site's locals hold its values only from its await's start until it resumes, and awaits do not nest, so the sites
    // share them by type: the k-th local of a type one site takes is the k-th of every other's. A local per site made each
    // method's locals grow with its awaits, and passes that keep every local's state at each instruction grew with their
    // square.
    public RuntimeAsyncSiteLocals Assign(ImmutableArray<RuntimeAsyncSite> sites)
    {
        var shared = new Dictionary<(CliTypeIdentity Type, int Ordinal), CilBodyLocal>();
        var locals = new List<CilBodyLocal>();
        var taken = new Dictionary<CliTypeIdentity, int>();
        CilBodyLocal Take(CliTypeIdentity type)
        {
            var ordinal = taken.GetValueOrDefault(type);
            taken[type] = ordinal + 1;
            if (!shared.TryGetValue((type, ordinal), out var local))
            {
                local = new CilBodyLocal(type);
                shared.Add((type, ordinal), local);
                locals.Add(local);
            }
            return local;
        }
        sites = [.. sites.Select(site =>
        {
            taken.Clear();
            return site with
            {
                Temporary = Take(site.FusedTask ?? site.Awaited),
                Spills = [.. site.SpillTypes.Select(Take)],
            };
        })];
        return new(sites, locals);
    }
}
