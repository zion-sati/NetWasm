// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Tests.RootPublication;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// A root stays unpublished only where the point may leave it so and its slot is known to hold null.
public sealed class DeferredRootSelectorTests
{
    private static readonly RootSource A = RootPublicationFixtures.A;
    private static readonly RootSource B = RootPublicationFixtures.B;

    private readonly DeferredRootSelector _selector = new();

    [Fact]
    public void ADeferrableRootWhoseSlotHoldsNullStaysUnpublished() =>
        Assert.Equal([A], Select(live: [A, B], deferrable: [A, B], knownZero: [0]));

    [Fact]
    public void ARootThePointMustPublishIsNotLeftOut() =>
        Assert.Equal([B], Select(live: [A, B], deferrable: [B], knownZero: [0, 1]));

    [Fact]
    public void ADeferrableRootThatIsNotLiveIsNotListed() =>
        Assert.Empty(Select(live: [B], deferrable: [A], knownZero: [0, 1]));

    [Fact]
    public void ARootWithoutASlotIsNotListed() =>
        Assert.Empty(Select(live: [A, B], deferrable: [A], knownZero: [0, 1], slotted: [B]));

    [Fact]
    public void NothingIsLeftOutWhereNoSlotIsKnownNull()
    {
        Assert.Empty(Select(live: [A], deferrable: [A], knownZero: null));
        Assert.Empty(Select(live: [A], deferrable: [A], knownZero: []));
    }

    [Fact]
    public void NothingIsLeftOutAtAPointThatCanGoOn() =>
        Assert.Empty(Select(live: [A], deferrable: [], knownZero: [0]));

    private ImmutableHashSet<RootSource> Select(
        RootSource[] live, RootSource[] deferrable, int[]? knownZero, RootSource[]? slotted = null)
    {
        var point = new SafepointRootMap(0, [.. live], []) { Deferrable = [.. deferrable] };
        var slots = new Dictionary<RootSource, int> { [A] = 0, [B] = 1 };
        var map = new MethodRootMap(EntryKey,
            (slotted ?? [A, B]).ToImmutableDictionary(source => source, source => slots[source]),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, point));
        return _selector.Select(map, point, knownZero is null ? null : RootSlotSet.Of(2, knownZero));
    }
}
