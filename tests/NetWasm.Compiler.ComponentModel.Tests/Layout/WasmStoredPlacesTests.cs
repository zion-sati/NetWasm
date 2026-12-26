// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmStoredPlacesTests
{
    private const int Base = 10;
    private const int Other = 11;

    [Fact]
    public void TheOnlyStoreOfAPlaceOwnsIt()
    {
        var place = Whole(8);

        Assert.True(Places(place).Owns(place));
        Assert.True(Places(place, place).Owns(place));
        Assert.True(Places(place, Whole(4), Whole(12), Narrow(7, 1), Narrow(12, 1)).Owns(place));
        Assert.False(Places().Owns(place));
        Assert.False(Places(Whole(4)).Owns(place));
    }

    // A store of one of its bytes, from any start a store can reach it from.
    [Theory]
    [InlineData(1, 8)]
    [InlineData(5, 4)]
    [InlineData(7, 2)]
    [InlineData(8, 1)]
    [InlineData(9, 1)]
    [InlineData(11, 8)]
    public void AStoreThatMeetsAPlaceTakesIt(ulong at, int width)
    {
        Assert.False(Places(Whole(8), Narrow(at, width)).Owns(Whole(8)));
        Assert.False(Places(Narrow(at, width), Whole(8)).Owns(Whole(8)));
        Assert.False(WasmStoredPlaces.Apart(Narrow(at, width), Whole(8), is64: false));
    }

    // The widest store at one start counts, whichever comes first.
    [Fact]
    public void StoresOfSeveralWidthsAtOneStartCountAsTheWidest()
    {
        Assert.False(Places(Whole(8), Narrow(4, 1), Narrow(4, 8)).Owns(Whole(8)));
        Assert.False(Places(Whole(8), Narrow(4, 8), Narrow(4, 1)).Owns(Whole(8)));
        Assert.True(Places(Whole(8), Narrow(4, 1), Narrow(4, 2)).Owns(Whole(8)));
    }

    // Two addresses nothing proves apart may be one.
    [Fact]
    public void AStoreThroughAnotherRootMayMeetEveryPlace()
    {
        var elsewhere = Whole(800) with { Root = Other };

        Assert.False(Places(Whole(8), elsewhere).Owns(Whole(8)));
        Assert.False(Places(Whole(8)).Owns(elsewhere));
        Assert.False(WasmStoredPlaces.Apart(elsewhere, Whole(8), is64: true));
    }

    // One address spelled two ways, or stored with another type, is not one place to hold.
    [Fact]
    public void AnotherSpellingOrTypeOfThePlaceDoesNotOwnIt()
    {
        var spelled = Whole(8) with { Base = Other };
        var typed = Whole(8) with { Memory = new(0x38, 4, true, true, 0x7D, 8) };
        var offset = Whole(8) with { Memory = Whole(8).Memory with { StaticOffset = 4 } };

        foreach (var different in (WasmLoopAccess[])[spelled, typed, offset, Narrow(8, 4)])
        {
            Assert.False(Places(different).Owns(Whole(8)));
            Assert.False(Places(Whole(8), different).Owns(Whole(8)));
        }
    }

    // A place before its root lies at the end of the address space, next to one after it.
    [Theory]
    [InlineData(false, 0xFFFF_FFFEUL)]
    [InlineData(true, 0xFFFF_FFFF_FFFF_FFFEUL)]
    public void DistancesWrapAtTheAddressWidth(bool is64, ulong below)
    {
        Assert.Equal(below, WasmStoredPlaces.Wrapped(ulong.MaxValue - 1, is64));
        Assert.False(new WasmStoredPlaces([Whole(0), Narrow(below, 4)], is64).Owns(Whole(0)));
        Assert.True(new WasmStoredPlaces([Whole(0), Narrow(below, 2)], is64).Owns(Whole(0)));
        Assert.False(WasmStoredPlaces.Apart(Narrow(below, 4), Whole(0), is64));
        Assert.True(WasmStoredPlaces.Apart(Narrow(below, 2), Whole(0), is64));
        Assert.True(WasmStoredPlaces.Apart(Narrow(4, 2), Whole(0), is64));
    }

    private static WasmStoredPlaces Places(params WasmLoopAccess[] stores) => new(stores, is64: false);

    // A 4-byte integer at the root plus the distance.
    private static WasmLoopAccess Whole(ulong at) => new(default, new(0x36, 4, true, true, I32, at), Base, Base, at);

    private static WasmLoopAccess Narrow(ulong at, int width) => new(default, new(0x3A, width, true, false, I32, at), Base, Base, at);
}
