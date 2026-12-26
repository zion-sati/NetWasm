// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitCodeNumbersCodecTests
{
    private static readonly UnitCodeNumbers Sample = new(
        [
            new(2, 1, new(Numbers.Type(5))),
            new(3, 4, new(new ProgramNumber(ProgramNumberKind.StaticField, 1_000_000).Plus(-8))),
            new(300, 2, new(Numbers.LastSubtype(11)) { From = Numbers.Type(5) }),
            new(400, 10, new NumberConstant(Numbers.Type(5)) { Lower = 0xFFFF_FFFE }),
        ],
        [[Numbers.Type(9), Numbers.Type(3), new ProgramNumber(ProgramNumberKind.TableSlot, int.MaxValue).Plus(4)], [Numbers.Type(1), Numbers.Type(1)]]);

    // Where a segment would hold the sample's orders: any places its offsets and lengths can name.
    private static readonly long[] Places = [UnitStoreFormat.Pack(0, 9), UnitStoreFormat.Pack(int.MaxValue, 300)];

    private static byte[] Written => UnitCodeNumbersCodec.Write(Sample, order => Places[Sample.Orders.IndexOf(order)]);

    private static UnitCodeNumbers Read(params byte[] bytes) =>
        UnitCodeNumbersCodec.Read(bytes, place => Sample.Orders[Array.IndexOf(Places, place)]);

    [Fact]
    public void ABodysNumbersReadBack()
    {
        var read = Read(Written);

        Assert.Equal(Sample.Places, read.Places);
        Assert.Equal(Sample.Orders.AsEnumerable(), read.Orders);
        Assert.InRange(Written.Length, 1, UnitCodeNumbersCodec.MaximumLength(Sample));
    }

    // The room a writer leaves holds the longest number and place there can be.
    [Fact]
    public void TheirRoomHoldsTheLongest()
    {
        var number = new ProgramNumber(ProgramNumberKind.StaticField, int.MinValue).Plus(int.MinValue);
        var longest = new UnitCodeNumbers([new(int.MaxValue - 10, 10, new(number) { From = number, Lower = uint.MaxValue })], [[number]]);

        var bytes = UnitCodeNumbersCodec.Write(longest, _ => UnitStoreFormat.Pack(int.MaxValue, int.MaxValue));

        Assert.InRange(bytes.Length, 1, UnitCodeNumbersCodec.MaximumLength(longest));
        Assert.Throws<ArgumentNullException>("numbers", () => UnitCodeNumbersCodec.MaximumLength(null!));
    }

    // Most methods take none, and the segment holds nothing for them.
    [Fact]
    public void NoNumbersTakeNoBytes()
    {
        Assert.Empty(UnitCodeNumbersCodec.Write(UnitCodeNumbers.None, _ => 0));
        Assert.Same(UnitCodeNumbers.None, Read());
        Assert.False(new UnitCodeNumbers([], [[Numbers.Type(1), Numbers.Type(2)]]).IsEmpty);
        Assert.Throws<ArgumentNullException>("numbers", () => UnitCodeNumbersCodec.Write(null!, _ => 0));
        Assert.Throws<ArgumentNullException>("orderPlace", () => UnitCodeNumbersCodec.Write(Sample, null!));
        Assert.Throws<ArgumentNullException>("order", () => UnitCodeNumbersCodec.Read([], null!));
    }

    // One place, 2^31 bytes in; one of length 1 at 2^31 - 1; one whose number is 2^31; an order 2^31 bytes in.
    [Theory]
    [InlineData(new byte[] { 1, 0x80, 0x80, 0x80, 0x80, 0x08 })]
    [InlineData(new byte[] { 1, 0xFF, 0xFF, 0xFF, 0xFF, 0x07, 1 })]
    [InlineData(new byte[] { 1, 0, 1, 0, 0, 0x80, 0x80, 0x80, 0x80, 0x08 })]
    [InlineData(new byte[] { 1, 0, 1, 0, 0, 0x80, 0x80, 0x80, 0x80, 0x70 })]
    [InlineData(new byte[] { 0, 1, 0x80, 0x80, 0x80, 0x80, 0x08 })]
    public void AnIntegerOutOfItsRangeIsDamage(byte[] bytes) => Assert.Throws<InvalidDataException>(() => Read(bytes));

    [Fact]
    public void BytesThatGoOnAreNotABodysNumbers() => Assert.Throws<InvalidDataException>(() => Read([.. Written, 0]));
}
