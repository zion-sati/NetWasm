// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.FreshObjects;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;

public sealed class FreshSlotReaderTests
{
    private readonly FreshSlotReader _reader = new(new FreshObjectDropper());

    private string Read(FreshObjectState state, (bool, int) slot, params (bool, int)[] exposed) => _reader.Read(Method(exposed), state, slot).Text();

    [Fact]
    public void ASlotGivesItsObjectOrACopy()
    {
        Assert.Equal("0 o1 l3=o1 o1{}", Read(State(Zero).In(1, (false, 3)).With(1), (false, 3)));
        Assert.Equal("l3", Read(State(), (false, 3)));
        Assert.Equal("a3", Read(State(), (true, 3), (false, 3)));
        // Its address is taken.
        Assert.Equal("?", Read(State(), (false, 3), (false, 3)));
    }

    // What is read may be any of the objects the slot may hold, so a use of it could reach each of them.
    [Fact]
    public void EveryObjectTheSlotMayHoldGoes()
    {
        var state = State(Object(1)).MaybeIn(1, (false, 0), (false, 1)).MaybeIn(2, (false, 0)).MaybeIn(3, (true, 0)).With(1).With(2).With(3);

        Assert.Equal("? l0 a0?o3 o3{}", Read(state, (false, 0)));
        Assert.Equal("o1 l2 l0?o1 l0?o2 l1?o1 a0?o3 o1{} o2{} o3{}", Read(state, (false, 2)));
    }

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => new FreshSlotReader(null!));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, State(), (false, 0)));
        Assert.Throws<ArgumentNullException>(() => _reader.Read(Method(), null!, (false, 0)));
    }
}
