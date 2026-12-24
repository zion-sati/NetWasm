// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncSitePlanner : IRuntimeAsyncSitePlanner
{
    private readonly IRuntimeAsyncSiteFinder _sites;
    private readonly ICompletingAwaitSplitter _splits;
    private readonly IRuntimeAsyncSiteLocalAssigner _locals;
    private readonly IRuntimeAsyncSavedValueFinder _saved;

    public RuntimeAsyncSitePlanner(
        IRuntimeAsyncSiteFinder sites,
        ICompletingAwaitSplitter splits,
        IRuntimeAsyncSiteLocalAssigner locals,
        IRuntimeAsyncSavedValueFinder saved)
    {
        _sites = sites ?? throw new ArgumentNullException(nameof(sites));
        _splits = splits ?? throw new ArgumentNullException(nameof(splits));
        _locals = locals ?? throw new ArgumentNullException(nameof(locals));
        _saved = saved ?? throw new ArgumentNullException(nameof(saved));
    }

    public RuntimeAsyncSitePlan Plan(RuntimeAsyncMethod method, CilMethodBody body)
    {
        var split = _splits.Split(body, _sites.Find(method, body));
        var reading = CilBodyDrafts.Read(body);
        var assigned = _locals.Assign(split.Suspending);
        var sites = _saved.Find(method, body, reading.Draft.Locals, assigned.Sites);
        return new(reading, split with { Suspending = sites }, assigned.Locals);
    }
}
