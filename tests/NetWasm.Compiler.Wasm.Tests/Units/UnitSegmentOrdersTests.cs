// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitSegmentOrdersTests
{
    private readonly UnitChunkedBuffer<byte> _blob = new(1 << 10);

    // Equal numbers, in an array of its own each time, as each method records them.
    private static ImmutableArray<ProgramNumber> Order(params int[] types) => [.. types.Select(Numbers.Type)];

    [Fact]
    public void AnOrderIsWrittenOnce()
    {
        var orders = new UnitSegmentOrders(_blob);
        var first = orders.Place(Order(1, 2, 3));
        var written = _blob.WrittenCount;

        Assert.Equal(first, orders.Place(Order(1, 2, 3)));
        Assert.Equal(written, _blob.WrittenCount);
        Assert.Equal((0, (int)written), UnitStoreFormat.Unpack(first));
    }

    // The same numbers in another order, fewer of them, and the same values of another kind.
    [Fact]
    public void AnotherOrderIsAnother()
    {
        var orders = new UnitSegmentOrders(_blob);

        long[] places =
        [
            orders.Place(Order(1, 2, 3)), orders.Place(Order(1, 3, 2)), orders.Place(Order(1, 2)),
            orders.Place([Numbers.LastSubtype(1), Numbers.Type(2), Numbers.Type(3)]), orders.Place([Numbers.Type(1).Plus(1), Numbers.Type(2), Numbers.Type(3)]),
        ];

        Assert.Equal(places.Length, places.Distinct().Count());
        Assert.Equal(_blob.WrittenCount, places.Sum(static place => (long)UnitStoreFormat.Unpack(place).Length));
    }

    [Fact]
    public void OnlyAnOrderItDoesNotHoldNeedsRoom()
    {
        var orders = new UnitSegmentOrders(_blob);
        var before = orders.Room([Order(1, 2), Order(3, 4, 5)]);
        orders.Place(Order(1, 2));

        Assert.Equal(UnitOrderCodec.MaximumLength(2) + UnitOrderCodec.MaximumLength(3), before);
        Assert.Equal(UnitOrderCodec.MaximumLength(3), orders.Room([Order(1, 2), Order(3, 4, 5)]));
        Assert.Throws<ArgumentNullException>("blob", () => new UnitSegmentOrders(null!));
    }
}
