// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// A virtual call whose site is not listed may reach any target its declaration has anywhere, and a listed site no read
// body makes (generated code, a caller the closure compiled other than from IL) passes its targets what the reducer does
// not see. Each declaration and each targets array is opened once, however many calls and sites name it.
internal sealed class UnseenSiteOpener : IUnseenSiteOpener
{
    public bool[] Open(bool[] boundary, ImmutableArray<ConstantCallEvaluation>[] calls, ProgramDictionary<string, DispatchCallSiteModel> sites,
        ILookup<string, DispatchCallSiteModel> declarations, MethodPlaces places)
    {
        var open = (bool[])boundary.Clone();
        var read = new HashSet<string>(StringComparer.Ordinal);
        var unlisted = new HashSet<string>(StringComparer.Ordinal);
        foreach (var evaluations in calls)
        {
            foreach (var call in evaluations)
            {
                if (call.DispatchSite is not { } site) continue;
                read.Add(site);
                if (!sites.ContainsKey(site)) unlisted.Add(call.Method.CanonicalName);
            }
        }
        var opened = new HashSet<ImmutableArray<DispatchTargetModel>>();
        foreach (var declaration in unlisted)
        {
            foreach (var site in declarations[declaration])
            {
                if (opened.Add(site.Targets)) Mark(open, places.Of(site.Targets));
            }
        }
        foreach (var (key, site) in sites)
        {
            if (!read.Contains(key) && opened.Add(site.Targets)) Mark(open, places.Of(site.Targets));
        }
        return open;
    }

    private static void Mark(bool[] open, int[] places)
    {
        foreach (var place in places) open[place] = true;
    }
}
