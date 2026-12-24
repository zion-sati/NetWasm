// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Tests.ScalarPromotion;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using static NetWasm.Compiler.Wasm.Tests.ScalarPromotion.PromotionFixture;

namespace NetWasm.Compiler.Wasm.Tests.Origins;

public sealed class DirectCallEffectApplierTests
{
    private static ImmutableHashSet<int> Set(params int[] values) => [.. values];

    private static ManagedByRefMethodEffects Effects(int[]? written = null, int[]? escaped = null, int[]? returned = null) =>
        new(Set(written ?? []), Set(escaped ?? []), Set(returned ?? []));

    private static AddressOriginScan Scan() =>
        new(new Dictionary<int, CliTypeIdentity> { [0] = CliTypeIdentity.Primitive("i4", CliValueKind.I4), [1] = CliTypeIdentity.Primitive("i4", CliValueKind.I4) });

    private static (AddressTakenPromotionRequest Request, CilInstruction Call) Setup(
        MethodInstanceModel target, ManagedByRefMethodEffects effects, PromotionFixture fixture)
    {
        var method = fixture.Method([fixture.Int32], Step(LocalAddress(0, 0)), Step(Call(1, target), CliValueKind.ManagedAddress));
        return (fixture.Request(method, target, effects), Call(1, target));
    }

    private static List<ImmutableHashSet<int>> Origins(params int[][] values) => [.. values.Select(Set)];

    [Fact]
    public void AnAddressPassedToACallIsSynchronizedAroundItAndConsumed()
    {
        var fixture = new PromotionFixture();
        var target = fixture.Target(CliValueKind.Void, fixture.ByRefInt32);
        var (request, call) = Setup(target, Effects(), fixture);
        var scan = Scan();
        var origins = Origins([0]);

        Assert.True(new DirectCallEffectApplier().Apply(scan, request, call, origins));

        Assert.Equal([0], scan.Synchronizations[1].Locals);
        Assert.Empty(scan.Synchronizations[1].Reloads);
        Assert.Empty(scan.Rejected);
        Assert.Empty(origins);
    }

    [Fact]
    public void ALocalTheCalleeWritesIsReloadedAfterTheCall()
    {
        var fixture = new PromotionFixture();
        var target = fixture.Target(CliValueKind.Void, fixture.ByRefInt32);
        var (request, call) = Setup(target, Effects(written: [0]), fixture);
        var scan = Scan();

        new DirectCallEffectApplier().Apply(scan, request, call, Origins([0]));

        Assert.Equal([0], scan.Synchronizations[1].Reloads);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnAddressTheCalleeKeepsOrReturnsRejectsItsLocal(bool escapes)
    {
        var fixture = new PromotionFixture();
        var target = fixture.Target(CliValueKind.Void, fixture.ByRefInt32);
        var (request, call) = Setup(target, escapes ? Effects(escaped: [0]) : Effects(returned: [0]), fixture);
        var scan = Scan();
        var origins = Origins([0]);

        Assert.True(new DirectCallEffectApplier().Apply(scan, request, call, origins));

        Assert.Equal([0], scan.Rejected);
        Assert.Empty(scan.Synchronizations);
        Assert.Empty(origins);
    }

    [Fact]
    public void AnArgumentWithoutAnAddressIsSkippedAndTheOthersKeepTheirPositions()
    {
        var fixture = new PromotionFixture();
        var target = fixture.Target(CliValueKind.Void, fixture.Int32, fixture.ByRefInt32);
        var (request, call) = Setup(target, Effects(written: [1]), fixture);
        var scan = Scan();

        new DirectCallEffectApplier().Apply(scan, request, call, Origins([], [1]));

        Assert.Equal([1], scan.Synchronizations[1].Locals);
        Assert.Equal([1], scan.Synchronizations[1].Reloads);
    }

    [Fact]
    public void AnInstanceReceiverIsTheFirstArgument()
    {
        var fixture = new PromotionFixture();
        var target = fixture.InstanceTarget(CliValueKind.Void, fixture.ByRefInt32);
        var (request, call) = Setup(target, Effects(written: [1]), fixture);
        var scan = Scan();

        new DirectCallEffectApplier().Apply(scan, request, call, Origins([], [0]));

        Assert.Equal([0], scan.Synchronizations[1].Reloads);
    }

    [Fact]
    public void ACallsOwnArgumentsLeaveTheStackBelowThemAlone()
    {
        var fixture = new PromotionFixture();
        var target = fixture.Target(CliValueKind.Void, fixture.ByRefInt32);
        var (request, call) = Setup(target, Effects(), fixture);
        var origins = Origins([1], [0]);

        new DirectCallEffectApplier().Apply(Scan(), request, call, origins);

        Assert.Equal([[1]], origins.Select(static origin => origin.Order().ToArray()));
    }

    [Theory]
    [InlineData(CliValueKind.Void, 0)]
    [InlineData(CliValueKind.I4, 1)]
    public void ACallsResultTakesTheStackWithNoAddress(CliValueKind result, int expected)
    {
        var fixture = new PromotionFixture();
        var target = fixture.Target(result, fixture.ByRefInt32);
        var (request, call) = Setup(target, Effects(), fixture);
        var origins = Origins([0]);

        new DirectCallEffectApplier().Apply(Scan(), request, call, origins);

        Assert.Equal(expected, origins.Count);
        Assert.All(origins, static origin => Assert.Empty(origin));
    }

    [Fact]
    public void CallsAtTheSameOffsetShareOneSynchronization()
    {
        var fixture = new PromotionFixture();
        var target = fixture.Target(CliValueKind.Void, fixture.ByRefInt32);
        var (request, call) = Setup(target, Effects(written: [0]), fixture);
        var scan = Scan();
        var applier = new DirectCallEffectApplier();

        applier.Apply(scan, request, call, Origins([0]));
        applier.Apply(scan, request, call, Origins([1]));

        Assert.Equal([0, 1], scan.Synchronizations[1].Locals.Order());
        Assert.Equal([0, 1], scan.Synchronizations[1].Reloads.Order());
    }

    [Fact]
    public void ACallWithNoAddressAmongItsArgumentsNeedsNoSynchronization()
    {
        var fixture = new PromotionFixture();
        var target = fixture.Target(CliValueKind.Void, fixture.ByRefInt32);
        var (request, call) = Setup(target, Effects(), fixture);
        var scan = Scan();
        var origins = Origins([[]]);

        Assert.True(new DirectCallEffectApplier().Apply(scan, request, call, origins));

        Assert.Empty(scan.Synchronizations);
        Assert.Empty(origins);
    }

    public static TheoryData<int> Unknown() => new() { 0, 1, 2, 3 };

    [Theory]
    [MemberData(nameof(Unknown))]
    public void ACallThePlanHasNoFactsForIsLeftForTheTrackerToReject(int scenario)
    {
        var fixture = new PromotionFixture();
        var target = fixture.Target(CliValueKind.Void, fixture.ByRefInt32);
        var (request, call) = Setup(target, Effects(), fixture);
        var key = new ManagedCallSiteKey(fixture.Caller, 1);
        var identity = new ManagedMethodIdentity(target.CanonicalName);
        request = scenario switch
        {
            0 => request with { CallSites = Lookups.Of(ImmutableDictionary<ManagedCallSiteKey, ManagedCallSite>.Empty) },
            1 => request with
            {
                CallSites = Lookups.Of(ImmutableDictionary<ManagedCallSiteKey, ManagedCallSite>.Empty
                    .Add(key, new ManagedCallSite(key, ManagedCallOperation.Virtual, identity, target, null))),
            },
            _ => request with { ByRefEffects = Lookups.Of(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty) },
        };
        var scan = Scan();
        var origins = scenario == 3 ? Origins() : Origins([0]);

        Assert.False(new DirectCallEffectApplier().Apply(scan, request, call, origins));

        Assert.Equal(scenario == 3 ? 0 : 1, origins.Count);
        Assert.Empty(scan.Rejected);
        Assert.Empty(scan.Synchronizations);
    }
}
