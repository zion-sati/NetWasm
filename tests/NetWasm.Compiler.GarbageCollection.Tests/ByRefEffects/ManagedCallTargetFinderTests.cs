// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

public sealed class ManagedCallTargetFinderTests
{
    private static readonly MethodDefinitionModel Callee = ByRefFixtures.Method(2, ByRefFixtures.Void);

    [Fact]
    public void AVirtualCallRunsItsSitesTargets()
    {
        var target = ByRefFixtures.Instance(Callee);

        Assert.Equal([target.CanonicalName], Virtual(new DispatchCallSiteModel("Self", 0x1a, target, [new(ByRefFixtures.Owner, target)])));
    }

    [Fact]
    public void AVirtualCallWithNoSiteNoTargetsOrOpenReceiversIsUnknown()
    {
        var target = ByRefFixtures.Instance(Callee);

        Assert.Null(Virtual(new DispatchCallSiteModel("Self", 0x1a, target, [])));
        Assert.Null(Virtual(new DispatchCallSiteModel("Self", 0x1a, target, [new(ByRefFixtures.Owner, target)]) { OpenReceivers = true }));
        Assert.Null(Virtual(new DispatchCallSiteModel("Other", 0x1a, target, [new(ByRefFixtures.Owner, target)])));
    }

    [Fact]
    public void AnInstanceWithABodyRunsIt() =>
        Assert.Equal(["Named"], Direct("Named", bodies: ["Named"], direct: "Direct"));

    [Theory]
    [InlineData(null)]
    [InlineData("Named")]
    public void AnotherCallRunsItsDefinitionsBody(string? identity) =>
        Assert.Equal(["Direct"], Direct(identity, bodies: [], direct: "Direct"));

    [Fact]
    public void ACallWithNoBodyIsUnknown() => Assert.Null(Direct("Named", bodies: [], direct: null));

    private static IReadOnlyCollection<string>? Virtual(DispatchCallSiteModel site) =>
        new ManagedCallTargetFinder().Find(
            ByRefFixtures.Request(ByRefFixtures.Empty()) with
            {
                DispatchCallSites = new Dictionary<string, DispatchCallSiteModel> { [site.Key] = site },
            },
            ByRefFixtures.I(0x1a, CilOperation.CallVirtual), new(Callee, null, ImmutableDictionary<int, ImmutableHashSet<int>>.Empty));

    private static IReadOnlyCollection<string>? Direct(string? identity, string[] bodies, string? direct) =>
        new ManagedCallTargetFinder().Find(
            ByRefFixtures.Request(ByRefFixtures.Empty()) with
            {
                Bodies = bodies.ToHashSet(),
                DirectIdentities = direct is null ? new Dictionary<EntityKey, string>() : new() { [Callee.Key] = direct },
            },
            ByRefFixtures.I(0, CilOperation.Call), new(Callee, identity, ImmutableDictionary<int, ImmutableHashSet<int>>.Empty));
}
