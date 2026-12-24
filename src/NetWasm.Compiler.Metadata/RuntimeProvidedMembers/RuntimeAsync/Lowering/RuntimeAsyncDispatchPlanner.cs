// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncDispatchPlanner : IRuntimeAsyncDispatchPlanner
{
    private readonly IRuntimeAsyncPointFinder _points;
    private readonly IRuntimeAsyncNestedRunFinder _runs;
    private readonly IRuntimeAsyncEntryPlanner _entries;
    private readonly IRuntimeAsyncRouteFinder _routes;
    private readonly IRuntimeAsyncLoopSiteFinder _loops;
    private readonly IRuntimeAsyncHandlerSkipFinder _skips;

    public RuntimeAsyncDispatchPlanner(
        IRuntimeAsyncPointFinder points,
        IRuntimeAsyncNestedRunFinder runs,
        IRuntimeAsyncEntryPlanner entries,
        IRuntimeAsyncRouteFinder routes,
        IRuntimeAsyncLoopSiteFinder loops,
        IRuntimeAsyncHandlerSkipFinder skips)
    {
        _points = points ?? throw new ArgumentNullException(nameof(points));
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _entries = entries ?? throw new ArgumentNullException(nameof(entries));
        _routes = routes ?? throw new ArgumentNullException(nameof(routes));
        _loops = loops ?? throw new ArgumentNullException(nameof(loops));
        _skips = skips ?? throw new ArgumentNullException(nameof(skips));
    }

    public RuntimeAsyncDispatchPlan Plan(
        CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites, IReadOnlyDictionary<int, CilBodyLabel> labels)
    {
        var outer = _points.Find(body, sites);
        var nested = _runs.Find(body, sites, outer);
        ImmutableArray<RuntimeAsyncPoint> all =
            [.. outer, .. nested.Values.SelectMany(runs => runs).Select(run => run.Point).OfType<RuntimeAsyncPoint>()];
        return new(
            _entries.Plan(body, outer, nested, labels),
            _routes.Find(sites, all, labels),
            _skips.Find(body, sites, labels),
            _loops.Find(body, sites));
    }
}
