// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

public sealed class FreshSlotWriterTests
{
    private readonly FreshSlotWriter _writer = new(new FreshObjectDropper());

    private string Write(FreshObjectState state, params (bool, int)[] exposed) => _writer.Write(Method(exposed), state, (false, 0)).Text();

    [Fact]
    public void ASlotHoldsTheObjectStoredToIt()
    {
        Assert.Equal("l0=o1 l1=o1 o1{}", Write(State(Object(1)).In(1, (false, 1)).With(1)));
        // The one it held stays known elsewhere.
        Assert.Equal("l0=o1 l1=o2 o1{} o2{}", Write(State(Object(1)).In(2, (false, 0), (false, 1)).With(1).With(2)));
        Assert.Equal("l0=o1 o1{}", Write(State(Object(1)).In(1, (false, 0)).With(1)));
    }

    [Fact]
    public void ASlotWrittenToHoldsWhatIsStoredOnly()
    {
        var state = State(Zero).MaybeIn(1, (false, 0), (false, 1), (true, 0)).MaybeIn(2, (false, 0)).With(1).With(2);

        Assert.Equal("l1?o1 a0?o1 o1{} o2{}", Write(state));
        Assert.Equal("l0=o2 l1?o1 a0?o1 o1{} o2{}", Write(state with { Stack = State(Object(2)).Stack }));
    }

    // Its former value is not what it holds now, wherever that was kept.
    [Fact]
    public void ACopyOfTheSlotIsNotKnownAnyMore()
    {
        Assert.Equal("? l1 a0 o1{1:?,2:l1} o2{1:a0,2:?}", Write(State(Local(0), Local(1), Argument(0), Zero)
            .With(1, (FirstKey, Local(0)), (SecondKey, Local(1))).With(2, (FirstKey, Argument(0)), (SecondKey, Local(0)))));
        Assert.Equal("o1{}", Write(State(Zero).In(1, (false, 0)).With(1)));
    }

    [Fact]
    public void AnObjectInASlotWhoseAddressIsTakenGoes()
    {
        Assert.Equal("", Write(State(Object(1)).In(1, (false, 1)).With(1), (false, 0)));
        Assert.Equal("l0=o1 o1{}", Write(State(Object(1)).With(1), (true, 0)));
    }

    [Fact]
    public void TheFirstObjectGoesOnceAsManySlotsHoldObjectsAsAStateKeeps()
    {
        var slots = Enumerable.Range(1, FreshSlotWriter.MaximumSlots - 1).Select(static index => (false, index)).ToArray();

        Assert.Equal(FreshSlotWriter.MaximumSlots, _writer.Write(Method(), State(Object(2)).In(1, slots).With(1).With(2), (false, 0)).Slots.Count);
        Assert.Equal("l0=o2 o2{}", Write(State(Object(2)).In(1, [.. slots, (true, 0)]).With(1).With(2)));
        Assert.Equal("", Write(State(Object(1)).In(1, [.. slots, (true, 0)]).With(1)));
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new FreshSlotWriter(null!));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(null!, State(), (false, 0)));
        Assert.Throws<ArgumentNullException>(() => _writer.Write(Method(), null!, (false, 0)));
    }
}
