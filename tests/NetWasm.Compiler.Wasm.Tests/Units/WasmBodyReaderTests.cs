// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class WasmBodyReaderTests
{
    // Two local groups (300 i32s, one f64), then the first instruction.
    [Fact]
    public void TheCodeStartsPastTheLocalDeclarations()
    {
        Assert.Equal(6, WasmBodyReader.AtCode([0x02, 0xAC, 0x02, 0x7F, 0x01, 0x7C, 0x0B]).Position);
        Assert.Equal(1, WasmBodyReader.AtCode([0x00, 0x0B]).Position);
    }

    [Fact]
    public void ALocalOfAGcReferenceTypeIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => WasmBodyReader.AtCode([0x01, 0x01, 0x63, 0x0B]).Position);
        Assert.Throws<InvalidDataException>(() => WasmBodyReader.AtCode([0x01, 0x01, 0x64, 0x0B]).Position);
    }

    [Theory]
    [InlineData(new byte[] { 0x00 }, 0L)]
    [InlineData(new byte[] { 0x3F }, 63L)]
    [InlineData(new byte[] { 0x7F }, -1L)]
    [InlineData(new byte[] { 0xC0, 0x00 }, 64L)]
    [InlineData(new byte[] { 0x80, 0x7F }, -128L)]
    [InlineData(new byte[] { 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x80, 0x7F }, long.MinValue)]
    public void ASignedNumberKeepsItsSign(byte[] bytes, long value)
    {
        var reader = new WasmBodyReader(bytes);

        Assert.Equal(value, reader.Signed());
        Assert.Equal(bytes.Length, reader.Position);
    }

    [Fact]
    public void AnUnsignedNumberIsReadToItsLastByte()
    {
        var reader = new WasmBodyReader([0xFF, 0xFF, 0xFF, 0xFF, 0x0F, 0x05]);

        Assert.Equal(uint.MaxValue, reader.Unsigned());
        Assert.Equal(5u, reader.Unsigned());
        Assert.Equal(ulong.MaxValue,
            new WasmBodyReader([0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x01]).Unsigned64());
    }

    [Fact]
    public void AnIndexIsGivenWithItsPlace()
    {
        var reader = new WasmBodyReader([0x10, 0xAC, 0x02]);
        reader.Seek(1);

        Assert.Equal(new WasmIndexOperand(1, 2, WasmIndexSpace.Function, 300), reader.Index(WasmIndexSpace.Function));
    }

    [Fact]
    public void SkippingStaysInTheBody()
    {
        var reader = new WasmBodyReader([1, 2, 3]);
        reader.Skip(2);

        Assert.Equal(3, reader.Byte());
        Assert.Throws<InvalidDataException>(static () => new WasmBodyReader([1, 2, 3]).Skip(4));
        Assert.Throws<InvalidDataException>(static () => new WasmBodyReader([]).Byte());
    }

    [Fact]
    public void ANumberThatIsTooLargeOrTooLongIsRejected()
    {
        Assert.Throws<InvalidDataException>(static () => new WasmBodyReader([0x80, 0x80, 0x80, 0x80, 0x10]).Unsigned());
        Assert.Throws<InvalidDataException>(static () => new WasmBodyReader(Endless).Unsigned64());
        Assert.Throws<InvalidDataException>(static () => new WasmBodyReader(Endless).Signed());
    }

    private static readonly byte[] Endless = [.. Enumerable.Repeat((byte)0x80, 11)];
}
