// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncDispatchPlannerTests
{
    private readonly Parts _parts = new();

    private RuntimeAsyncDispatchPlanner Planner() => new(_parts, _parts, _parts, _parts, _parts, _parts);

    // The routes go through the outer points and those of the nested runs.
    [Fact]
    public void PlansWhereEachDispatchEntersAndRoutes()
    {
        var body = Body((CilOperation.Nop, null), (CilOperation.Return, null));
        ImmutableArray<RuntimeAsyncSite> sites = [Site(1, 0)];
        var labels = new Dictionary<int, CilBodyLabel>();

        var plan = Planner().Plan(body, sites, labels);

        Assert.Same(_parts.Entries, plan.Entries);
        Assert.Same(_parts.Routes, plan.Routes);
        Assert.Same(_parts.Skips, plan.Skips);
        Assert.Same(_parts.Loops, plan.InLoops);
        Assert.Equal([_parts.Outer, _parts.Inner], _parts.Routed);
        Assert.Same(labels, _parts.Labels);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncDispatchPlanner(null!, _parts, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncDispatchPlanner(_parts, null!, _parts, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncDispatchPlanner(_parts, _parts, null!, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncDispatchPlanner(_parts, _parts, _parts, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncDispatchPlanner(_parts, _parts, _parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncDispatchPlanner(_parts, _parts, _parts, _parts, _parts, null!));
    }

    private sealed class Parts : IRuntimeAsyncPointFinder, IRuntimeAsyncNestedRunFinder, IRuntimeAsyncEntryPlanner,
        IRuntimeAsyncRouteFinder, IRuntimeAsyncLoopSiteFinder, IRuntimeAsyncHandlerSkipFinder
    {
        public RuntimeAsyncPoint Outer { get; } = new(0, 1, false, 0);

        public RuntimeAsyncPoint Inner { get; } = new(0, 1, true, 0);

        public RuntimeAsyncEntries Entries { get; } = LoweringFixtures.Entries();

        public RuntimeAsyncRoutes Routes { get; } = LoweringFixtures.Routes();

        public Dictionary<int, RuntimeAsyncHandlerSkip> Skips { get; } = [];

        public HashSet<int> Loops { get; } = [];

        public ImmutableArray<RuntimeAsyncPoint> Routed { get; private set; }

        public IReadOnlyDictionary<int, CilBodyLabel>? Labels { get; private set; }

        public ImmutableArray<RuntimeAsyncPoint> Find(CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites) => [Outer];

        public ImmutableDictionary<int, ImmutableArray<RuntimeAsyncProtectedRun>> Find(CilMethodBody body,
            ImmutableArray<RuntimeAsyncSite> sites, ImmutableArray<RuntimeAsyncPoint> points) =>
            ImmutableDictionary<int, ImmutableArray<RuntimeAsyncProtectedRun>>.Empty.Add(0,
                [new(Inner, new(), [1]), new(null, new(), [2])]);

        public RuntimeAsyncEntries Plan(CilMethodBody body, ImmutableArray<RuntimeAsyncPoint> points,
            ImmutableDictionary<int, ImmutableArray<RuntimeAsyncProtectedRun>> runs,
            IReadOnlyDictionary<int, CilBodyLabel> labels) => Entries;

        public RuntimeAsyncRoutes Find(ImmutableArray<RuntimeAsyncSite> sites, ImmutableArray<RuntimeAsyncPoint> points,
            IReadOnlyDictionary<int, CilBodyLabel> labels)
        {
            (Routed, Labels) = (points, labels);
            return Routes;
        }

        IReadOnlySet<int> IRuntimeAsyncLoopSiteFinder.Find(CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites) => Loops;

        IReadOnlyDictionary<int, RuntimeAsyncHandlerSkip> IRuntimeAsyncHandlerSkipFinder.Find(CilMethodBody body,
            ImmutableArray<RuntimeAsyncSite> sites, IReadOnlyDictionary<int, CilBodyLabel> labels) => Skips;
    }
}
