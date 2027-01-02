// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitNumberPlacerTests
{
    // i32.const 3; call 65; i64.const 300; f32.const with the bytes of an i32.const; i32.const 5; end
    private static readonly byte[] Body =
        [0x00, 0x41, 0x03, 0x10, 0x41, 0x42, 0xAC, 0x02, 0x43, 0x41, 0x05, 0x41, 0x05, 0x41, 0x05, 0x0B];

    [Fact]
    public void ANumberIsWhereTheConstantOfItsPlaceIs()
    {
        var places = new UnitNumberPlacer().Place(Body, new(3, [new(1, new(Numbers.Type(300))), new(2, new(Numbers.LastSubtype(5)))], []));

        Assert.Equal([new(6, 2, new(Numbers.Type(300))), new(14, 1, new(Numbers.LastSubtype(5)))], places);
    }

    [Fact]
    public void ABodyWithoutNumbersIsNotRead() => Assert.Empty(new UnitNumberPlacer().Place([0xFF], EmittedNumbers.None));

    // An instruction written as bytes is not counted, so the numbers would be looked for in the wrong constants.
    [Theory]
    [InlineData(3, 1, 301, "constant 1 is not NumberConstant")]
    [InlineData(4, 1, 300, "it has 3 integer constants, but emission recorded 4")]
    [InlineData(2, 1, 300, "it has 3 integer constants, but emission recorded 2")]
    [InlineData(4, 3, 300, "it has 3 integer constants, but emission recorded 4")]
    public void NumbersThatAreNotWhereEmissionPutThemAreRefused(int constants, int ordinal, int value, string why)
    {
        var numbers = new EmittedNumbers(constants, [new(ordinal, new(Numbers.Type(value)))], []);

        Assert.Contains(why, Assert.Throws<InvalidOperationException>(() => new UnitNumberPlacer().Place(Body, numbers)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsABodyAndItsNumbers()
    {
        Assert.Throws<ArgumentNullException>("body", () => new UnitNumberPlacer().Place(null!, EmittedNumbers.None));
        Assert.Throws<ArgumentNullException>("numbers", () => new UnitNumberPlacer().Place([], null!));
    }
}
