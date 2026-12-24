// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.RootPublication;

public sealed class StoredRootSlotSelectorTests
{
    private static readonly RootSource A = RootPublicationFixtures.A;
    private static readonly RootSource B = RootPublicationFixtures.B;

    private static StoredRootSlots Select(
        RootSource?[] bySlot,
        bool constructorCall = false,
        RootSource[]? deferrable = null,
        int[]? knownZero = null,
        int[]? unchanged = null,
        RootSource[]? authoritative = null)
    {
        var sources = bySlot.Where(source => source is not null).Select(source => source!.Value).ToArray();
        var (context, point) = RootPublicationFixtures.Safepoint();
        var slots = bySlot.Select((source, slot) => (source, slot)).Where(entry => entry.source is not null)
            .ToImmutableDictionary(entry => entry.source!.Value, entry => entry.slot);
        var safepoint = new SafepointRootMap(0, [.. sources], []) { Deferrable = [.. deferrable ?? []] };
        context = context with
        {
            RootMap = new(EntryKey, slots, ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, safepoint)),
            RootClearElisions = knownZero is null
                ? ImmutableDictionary<(int, bool), RootSlotSet>.Empty
                : ImmutableDictionary<(int, bool), RootSlotSet>.Empty.Add((0, constructorCall), RootSlotSet.Of(bySlot.Length, knownZero)),
            RootValueElisions = unchanged is null
                ? ImmutableDictionary<int, RootSlotSet>.Empty
                : ImmutableDictionary<int, RootSlotSet>.Empty.Add(0, RootSlotSet.Of(bySlot.Length, unchanged)),
            AuthoritativeRootSlots = (authoritative ?? []).ToImmutableDictionary(source => source, source => slots[source]),
        };
        return new StoredRootSlotSelector(new DeferredRootSelector()).Select(RootPublicationFixtures.Site(context, safepoint, bySlot, constructorCall));
    }

    [Fact]
    public void TheDeferredRootsAreRequired() =>
        Assert.Throws<ArgumentNullException>(() => new StoredRootSlotSelector(null!));

    [Fact]
    public void EverySlotIsStoredWhenNothingIsElided()
    {
        var stored = Select([A, null, B]);

        Assert.Equal([0, 1, 2], stored.Slots.Order());
        Assert.True(stored.PublishesLiveRoot);
    }

    [Fact]
    public void AValueTheSlotAlreadyHoldsIsNotStoredAgain() =>
        Assert.Equal([1], Select([A, B], unchanged: [0]).Slots);

    [Fact]
    public void AConstructorCallStoresEvenAValueTheSlotHolds() =>
        Assert.Equal([0, 1], Select([A, B], constructorCall: true, unchanged: [0]).Slots.Order());

    [Fact]
    public void AnUnusedSlotKnownToBeZeroIsNotCleared() =>
        Assert.Equal([0], Select([A, null], knownZero: [1]).Slots);

    [Fact]
    public void ALiveRootIsStoredWhereItsSlotIsKnownToBeZero() =>
        Assert.Equal([0, 1], Select([A, null], knownZero: [0]).Slots.Order());

    [Fact]
    public void ADeferredRootIsLeftWhereItsSlotIsZeroAndPublishesNoLiveRoot()
    {
        var stored = Select([A], deferrable: [A], knownZero: [0]);

        Assert.Empty(stored.Slots);
        Assert.False(stored.PublishesLiveRoot);
    }

    [Fact]
    public void ADeferrableRootIsStoredWhereItsSlotMayHoldAValue()
    {
        var stored = Select([A], deferrable: [A]);

        Assert.Equal([0], stored.Slots);
        Assert.True(stored.PublishesLiveRoot);
    }

    [Fact]
    public void ALiveRootBesideADeferredOneStillPublishesALiveRoot()
    {
        var stored = Select([A, B], deferrable: [A], knownZero: [0]);

        Assert.Equal([1], stored.Slots);
        Assert.True(stored.PublishesLiveRoot);
    }

    [Fact]
    public void AConstructorCallDefersNothing()
    {
        var stored = Select([A], constructorCall: true, deferrable: [A], knownZero: [0]);

        Assert.Equal([0], stored.Slots);
        Assert.True(stored.PublishesLiveRoot);
    }

    [Fact]
    public void AnAuthoritativeRootIsNotStored() =>
        Assert.Equal([1], Select([A, B], authoritative: [A]).Slots);
}
