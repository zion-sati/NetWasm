// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Buffers;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitOrderCodecTests
{
    private static readonly ProgramNumber Longest = new ProgramNumber(ProgramNumberKind.StaticField, int.MinValue).Plus(int.MinValue);

    public static TheoryData<ProgramNumber[]> Orders => new()
    {
        Array.Empty<ProgramNumber>(),
        new[] { Numbers.Type(9), Numbers.Type(3), new ProgramNumber(ProgramNumberKind.TableSlot, int.MaxValue).Plus(4) },
        new[] { new(ProgramNumberKind.StaticField, int.MaxValue), Longest, new(ProgramNumberKind.StaticField, int.MaxValue) },
    };

    private static byte[] Written(params ImmutableArray<ProgramNumber> order)
    {
        var bytes = new ArrayBufferWriter<byte>();
        UnitOrderCodec.Write(bytes, order);
        return bytes.WrittenSpan.ToArray();
    }

    [Theory]
    [MemberData(nameof(Orders))]
    public void AnOrderReadsBackAndFitsItsRoom(ProgramNumber[] order)
    {
        var bytes = Written([.. order]);

        Assert.Equal(order, UnitOrderCodec.Read(bytes));
        Assert.InRange(bytes.Length, 1, UnitOrderCodec.MaximumLength(order.Length));
    }

    [Fact]
    public void BytesThatGoOnAreNoOrder() =>
        Assert.Throws<InvalidDataException>(() => UnitOrderCodec.Read([.. Written(Numbers.Type(1), Numbers.Type(2)), 0]));

    // One number, of 2^31.
    [Fact]
    public void AnIntegerOutOfItsRangeIsDamage() =>
        Assert.Throws<InvalidDataException>(() => UnitOrderCodec.Read([1, 0, 0x80, 0x80, 0x80, 0x80, 0x08, 0]));
}
