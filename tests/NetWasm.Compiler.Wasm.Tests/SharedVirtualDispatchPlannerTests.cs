// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class SharedVirtualDispatchPlannerTests
{
    private static readonly EntityKey Intrinsic = EmitterTestSupport.StringLengthKey;

    [Fact]
    public void ASiteWithEnoughTargetsShares()
    {
        var policy = new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(new FakeIntrinsics()));

        Assert.True(policy.Shares(Site("Run", SharedVirtualDispatch.MinimumTargets)));
        Assert.False(policy.Shares(Site("Run", SharedVirtualDispatch.MinimumTargets - 1)));
        Assert.False(policy.Shares(Site("Run", SharedVirtualDispatch.MinimumTargets) with { Targets = default }));
    }

    [Fact]
    public void ASiteAnotherWayServesBetterDoesNotShare()
    {
        var policy = new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(new FakeIntrinsics()));
        var site = Site("Run", SharedVirtualDispatch.MinimumTargets);
        var one = site.Targets[0].Method;

        Assert.False(policy.Shares(site with { SharesObjectDispatch = true }));
        Assert.False(policy.Shares(site with
        {
            PreciseTargets = true,
            Targets = [.. site.Targets.Select(target => target with { Method = one })],
        }));
        Assert.False(policy.Shares(site with { Declaration = Method("Run", isFinal: true) }));
        Assert.False(policy.Shares(site with { Targets = site.Targets.SetItem(3, Target(3, Intrinsic)) }));
    }

    // A patch may give the site another method: it shares with one target, with none, and with several that run one
    // method. A final method stays the only one, but a site no receiver reaches yet has nothing to call directly.
    [Fact]
    public void ASiteAPatchMayAddReceiversToSharesHoweverFewItHas()
    {
        var policy = new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(new FakeIntrinsics()));
        var site = Site("Run", 1) with { OpenReceivers = true, PreciseTargets = true };
        var final = Method("Run", isFinal: true);

        Assert.True(policy.Shares(site));
        Assert.True(policy.Shares(site with { Targets = [] }));
        Assert.False(policy.Shares(site with { Declaration = final }));
        Assert.True(policy.Shares(site with { Declaration = final, Targets = [] }));
        Assert.False(policy.Shares(site with { SharesObjectDispatch = true }));
        Assert.False(policy.Shares(site with { Targets = [Target(1, Intrinsic)] }));
        Assert.False(policy.Shares(site with { Targets = default }));
    }

    // The sharing sites of a declaration together give its targets, a receiver type once, in name order.
    [Fact]
    public void PlansADeclarationsTargetsOnce()
    {
        var first = Site("Run", 2) with { Targets = [Target(5), Target(1)] };
        var second = Site("Run", 2) with { Targets = [Target(3), Target(5)] };
        var planner = new SharedVirtualDispatchPlanner(new Sharing(site => site.Declaration.Definition.Name != "Alone"));

        var plans = planner.Plan([Site("Stop", 1), first, Site("Alone", 1), second]);

        Assert.Equal(new[] { first.Declaration.CanonicalName, Method("Stop").CanonicalName }.Order(StringComparer.Ordinal),
            plans.Select(plan => plan.Declaration.CanonicalName));
        var run = Assert.Single(plans, plan => ReferenceEquals(plan.Declaration, first.Declaration));
        Assert.Equal([Target(1).ReceiverType, Target(3).ReceiverType, Target(5).ReceiverType], run.Targets.Select(target => target.ReceiverType));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new SharedVirtualDispatchPolicy(null!));
        Assert.Throws<ArgumentNullException>(() => new SharedVirtualDispatchPlanner(null!));
        Assert.Throws<ArgumentNullException>(() => new SharedVirtualDispatchPolicy(new IntrinsicTargetFinder(new FakeIntrinsics())).Shares(null!));
        Assert.Throws<ArgumentNullException>(() => { new SharedVirtualDispatchPlanner(new Sharing(_ => true)).Plan(null!); });
    }

    private static DispatchCallSiteModel Site(string method, int targets) =>
        new("caller", 0, Method(method), [.. Enumerable.Range(1, targets).Select(index => Target(index))]);

    private static DispatchTargetModel Target(int index, EntityKey? key = null) => new(
        CliTypeIdentity.Named(EmitterTestSupport.Assembly, "", $"Receiver{index}", isValueType: false),
        Method($"Target{index}", key: key ?? EmitterTestSupport.Key(0x06001000 + index)));

    private static MethodInstanceModel Method(string name, bool isFinal = false, EntityKey? key = null)
    {
        var definition = new FakeProgram().GetMethod(EmitterTestSupport.EntryKey) with
        {
            Name = name,
            IsFinal = isFinal,
            Key = key ?? EmitterTestSupport.Key(0x06002000 + name.Length),
        };
        return new(definition, CliTypeIdentity.Named(EmitterTestSupport.Assembly, "Test", name, isValueType: false), [], definition.Signature);
    }

    private sealed class Sharing(Func<DispatchCallSiteModel, bool> shares) : ISharedVirtualDispatchPolicy
    {
        public bool Shares(DispatchCallSiteModel site) => shares(site);
    }
}
