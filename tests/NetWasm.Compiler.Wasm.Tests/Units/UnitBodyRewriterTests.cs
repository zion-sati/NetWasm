// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitBodyRewriterTests
{
    private static readonly byte[] Body = WasmIndexOperandScannerTests.Body;

    [Fact]
    public void TheSameValuesReproduceTheBody()
    {
        Assert.Equal(Body, new UnitBodyRewriter().Rewrite(Body, Indices(Body, [])).Body);
    }

    [Fact]
    public void EachIndexIsWrittenAtItsMinimalLength()
    {
        var rewritten = new UnitBodyRewriter().Rewrite(Body, Indices(Body, new()
        {
            [(WasmIndexSpace.Function, 300)] = 5,
            [(WasmIndexSpace.Type, 64)] = 63,
            [(WasmIndexSpace.Tag, 1)] = 200,
        }));

        Assert.Equal(Body.Length - 1 - 1 + 1, rewritten.Body.Length);
        ImmutableArray<WasmIndexOperand> expected =
        [
            new(6, 1, WasmIndexSpace.Function, 5),
            new(8, 1, WasmIndexSpace.Tag, 0),
            new(10, 1, WasmIndexSpace.Type, 63, IsSigned33: true),
            new(16, 2, WasmIndexSpace.Tag, 200),
            new(24, 1, WasmIndexSpace.Memory, 0),
            new(25, 1, WasmIndexSpace.Memory, 0),
        ];
        Assert.Equal(expected, new WasmIndexOperandScanner().Scan(rewritten.Body));
        Assert.Equal(expected.Select(operand => (operand.Offset, operand.Length)), rewritten.Places);
        // A non-negative s33 whose seventh bit is set needs a continuation byte.
        var widened = new UnitBodyRewriter().Rewrite(rewritten.Body, Indices(rewritten.Body, new() { [(WasmIndexSpace.Type, 63)] = 64 }));
        Assert.Equal(new WasmIndexOperand(10, 2, WasmIndexSpace.Type, 64, IsSigned33: true), new WasmIndexOperandScanner().Scan(widened.Body)[2]);
    }

    // i32.const and i64.const are signed, so an address whose seventh bit is set takes one more byte than an index does.
    [Theory]
    [InlineData(63, 0, new byte[] { 0x3F })]
    [InlineData(64, 0, new byte[] { 0xC0, 0x00 })]
    [InlineData(60, 4, new byte[] { 0xC0, 0x00 })]
    [InlineData(8191, 0, new byte[] { 0xFF, 0x3F })]
    [InlineData(8192, 0, new byte[] { 0x80, 0xC0, 0x00 })]
    [InlineData(-1, 0, new byte[] { 0x7F })]
    [InlineData(-65, 0, new byte[] { 0xBF, 0x7F })]
    public void ANumberIsWrittenSigned(int value, int offset, byte[] expected)
    {
        var place = new UnitNumberPlace(2, 1, new(new ProgramNumber(ProgramNumberKind.StaticField, value).Plus(offset)));

        var rewritten = new UnitBodyRewriter().Rewrite([0x00, 0x41, 0x05, 0x0B], [UnitBodyEdit.Of(place)]);

        Assert.Equal([0x00, 0x41, .. expected, 0x0B], rewritten.Body);
        Assert.Equal([(2, expected.Length)], rewritten.Places);
    }

    [Fact]
    public void ANumberInTheUpperHalfOfAConstantIsWrittenWithTheLowerHalf()
    {
        var constant = new NumberConstant(new(ProgramNumberKind.Type, 7)) { Lower = 0x8000_0001 };

        var rewritten = new UnitBodyRewriter().Rewrite([0x00, 0x42, 0x05, 0x0B], [UnitBodyEdit.Of(new UnitNumberPlace(2, 1, constant))]);

        var reader = new WasmBodyReader(rewritten.Body);
        reader.Seek(2);
        Assert.Equal((7L << 32) | 0x8000_0001, reader.Signed());
    }

    [Fact]
    public void EditsThatAreNotTheBodysInOrderAreRefused()
    {
        var edits = Indices(Body, []);

        Assert.Throws<ArgumentException>(() => new UnitBodyRewriter().Rewrite(Body, [edits[1], edits[0]]));
        Assert.Throws<ArgumentException>(() => new UnitBodyRewriter().Rewrite(Body, [new(Body.Length - 1, 2, 0, IsSigned: false)]));
    }

    private static UnitBodyEdit[] Indices(byte[] body, Dictionary<(WasmIndexSpace, uint), uint> now) =>
        [.. new WasmIndexOperandScanner().Scan(body).Select(operand =>
            UnitBodyEdit.Of(operand with { Index = now.GetValueOrDefault((operand.Space, operand.Index), operand.Index) }))];
}
