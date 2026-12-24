// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Expansion.ExpansionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class IntrinsicTypeRootGrowerTests
{
    private readonly ExpansionSession _closure = new();
    private readonly CliTypeIdentity _box;

    public IntrinsicTypeRootGrowerTests() => _box = _closure.World.Define("Test.Box").Identity;

    private void Reach(MethodInstanceModel method)
    {
        _closure.Ledger.MethodInstances.Add(method.CanonicalName, method);
        _closure.Ledger.MethodInstanceOrder.Add(method);
    }

    [Fact]
    public void PlansFromTheMethodsReachedSinceTheLastPlan()
    {
        var first = Instance("First", _box, 0x06000001);
        var second = Instance("Second", _box, 0x06000002);
        var planner = new RootPlanner(RuntimeIntrinsicTypeRootPlan.Empty);
        var grower = new IntrinsicTypeRootGrower(planner, new Reached(_box));
        var known = new RuntimeIntrinsicTypeRoots();
        Reach(first);
        grower.Grow(_closure.Session, known);
        Reach(second);

        Assert.Same(RuntimeIntrinsicTypeRootPlan.Empty, grower.Grow(_closure.Session, known));

        Assert.Equal([first, second], planner.Methods);
        Assert.Equal([_box, _box], planner.Types);
        Assert.Equal(2, known.MethodsRead);
        Assert.Same(known, planner.Known);
    }

    [Fact]
    public void RejectsAReachOrderThatLostAMethod()
    {
        _closure.Ledger.MethodInstanceOrder.Add(Instance("Lost", _box, 0x06000001));

        Assert.Throws<InvalidOperationException>(() => new IntrinsicTypeRootGrower(
            new RootPlanner(RuntimeIntrinsicTypeRootPlan.Empty), new Reached()).Grow(_closure.Session, new()));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new IntrinsicTypeRootGrower(null!, new Reached()));
        Assert.Throws<ArgumentNullException>(() => new IntrinsicTypeRootGrower(new RootPlanner(RuntimeIntrinsicTypeRootPlan.Empty), null!));
    }
}
