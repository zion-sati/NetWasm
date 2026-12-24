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

public sealed class RuntimeAsyncSitePlannerTests
{
    private readonly Parts _parts = new();

    private RuntimeAsyncSitePlanner Planner() => new(_parts, _parts, _parts, _parts);

    // Only the awaits that suspend get locals and saved values.
    [Fact]
    public void FindsSplitsAndEquipsTheAwaits()
    {
        var method = Lowered();
        var body = Body((CilOperation.Nop, null), (CilOperation.Return, null));

        var plan = Planner().Plan(method, body);

        Assert.Same(body, _parts.Body);
        Assert.Same(_parts.Found[0], _parts.Split[0]);
        Assert.Same(_parts.Suspending[0], _parts.Assigned[0]);
        Assert.Same(_parts.Equipped[0], _parts.Saved[0]);
        Assert.Same(plan.Reading.Draft.Locals.AsEnumerable().FirstOrDefault(), _parts.BodyLocals.FirstOrDefault());
        Assert.Equal([0, 1], plan.Reading.Labels.Keys.Where(offset => offset < 2).Order());
        Assert.Same(_parts.Result[0], Assert.Single(plan.Split.Suspending));
        Assert.Same(_parts.Completing, plan.Split.Completing);
        Assert.Same(_parts.Locals, plan.Locals);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSitePlanner(null!, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSitePlanner(_parts, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSitePlanner(_parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSitePlanner(_parts, _parts, _parts, null!));
    }

    private sealed class Parts : IRuntimeAsyncSiteFinder, ICompletingAwaitSplitter, IRuntimeAsyncSiteLocalAssigner,
        IRuntimeAsyncSavedValueFinder
    {
        public ImmutableArray<RuntimeAsyncSite> Found { get; } = [Site(1, 0)];

        public ImmutableArray<RuntimeAsyncSite> Suspending { get; } = [Site(2, 0)];

        public ImmutableArray<RuntimeAsyncSite> Equipped { get; } = [Site(3, 0)];

        public ImmutableArray<RuntimeAsyncSite> Result { get; } = [Site(4, 0)];

        public Dictionary<int, RuntimeAsyncSite> Completing { get; } = [];

        public IReadOnlyList<CilBodyLocal> Locals { get; } = [new(Integer)];

        public CilMethodBody? Body { get; private set; }

        public ImmutableArray<RuntimeAsyncSite> Split { get; private set; }

        public ImmutableArray<RuntimeAsyncSite> Assigned { get; private set; }

        public ImmutableArray<RuntimeAsyncSite> Saved { get; private set; }

        public ImmutableArray<CilBodyLocal> BodyLocals { get; private set; }

        public ImmutableArray<RuntimeAsyncSite> Find(RuntimeAsyncMethod method, CilMethodBody body)
        {
            Body = body;
            return Found;
        }

        RuntimeAsyncSiteSplit ICompletingAwaitSplitter.Split(CilMethodBody body, ImmutableArray<RuntimeAsyncSite> sites)
        {
            Split = sites;
            return new(Suspending, Completing);
        }

        public RuntimeAsyncSiteLocals Assign(ImmutableArray<RuntimeAsyncSite> sites)
        {
            Assigned = sites;
            return new(Equipped, Locals);
        }

        public ImmutableArray<RuntimeAsyncSite> Find(RuntimeAsyncMethod method, CilMethodBody body,
            IReadOnlyList<CilBodyLocal> locals, ImmutableArray<RuntimeAsyncSite> sites)
        {
            (BodyLocals, Saved) = ([.. locals], sites);
            return Result;
        }
    }
}
