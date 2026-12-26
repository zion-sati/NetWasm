// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.StaticData;
using Xunit;

namespace NetWasm.Compiler.Core.Tests.StaticData;

public sealed class StaticDataAllocatorTests
{
    private static readonly StaticDataKey Name = new(StaticDataKind.StringLiteral, "name");
    private static readonly StaticDataKey Other = new(StaticDataKind.StringLiteral, "other");

    [Fact]
    public void DataLiesAfterTheDataBeforeItAtItsAlignment()
    {
        var space = new StaticDataSpace(17);
        var allocator = new StaticDataAllocator(space);

        Assert.Equal(20, allocator.Allocate(Name, 6, 4));
        Assert.Equal(26, allocator.Allocate(Other, 0, 1));
        Assert.Equal(32, allocator.Allocate(Other, 3, 8));

        Assert.Equal(35, space.Next);
        Assert.Equal([new(Name, new(20, 6)), new(Other, new(26, 0)), new(Other, new(32, 3))], space.Placed);
    }

    // The running program's code and objects hold its addresses.
    [Theory]
    [InlineData(12)]
    [InlineData(5)]
    public void DataTheRunningProgramHasStaysWhereItIs(int size)
    {
        var space = new StaticDataSpace(500) { Kept = Kept(new(64, 12)) };

        Assert.Equal(64, new StaticDataAllocator(space).Allocate(Name, size, 8));

        Assert.Equal(500, space.Next);
        Assert.Equal([new(Name, new(64, 12))], space.Placed);
    }

    [Theory]
    [InlineData(13, 4)]
    [InlineData(12, 16)]
    public void DataTheRunningProgramHasMovesWhereItNoLongerFits(int size, int alignment)
    {
        var space = new StaticDataSpace(512) { Kept = Kept(new(72, 12)) };

        Assert.Equal(512, new StaticDataAllocator(space).Allocate(Name, size, alignment));

        Assert.Equal(512 + size, space.Next);
    }

    [Fact]
    public void AKindWithRoomGetsItBeyondItsSize()
    {
        var space = new StaticDataSpace(100)
        {
            Rooms = ImmutableDictionary<StaticDataKind, int>.Empty.Add(StaticDataKind.TypeTable, 50),
        };
        var allocator = new StaticDataAllocator(space);

        Assert.Equal(100, allocator.Allocate(new(StaticDataKind.TypeTable, ""), 10, 1));
        Assert.Equal(160, allocator.Allocate(Name, 10, 1));

        Assert.Equal(new StaticDataPlacement(100, 60), space.Placed[0].Value);
    }

    [Fact]
    public void ItNeedsASpaceASizeAndAnAlignment()
    {
        var allocator = new StaticDataAllocator(new(0));

        Assert.Throws<ArgumentNullException>("space", () => new StaticDataAllocator(null!));
        Assert.Throws<ArgumentOutOfRangeException>("size", () => allocator.Allocate(Name, -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>("alignment", () => allocator.Allocate(Name, 1, 0));
    }

    private static ImmutableDictionary<StaticDataKey, StaticDataPlacement> Kept(StaticDataPlacement placement) =>
        ImmutableDictionary<StaticDataKey, StaticDataPlacement>.Empty.Add(Name, placement);
}
