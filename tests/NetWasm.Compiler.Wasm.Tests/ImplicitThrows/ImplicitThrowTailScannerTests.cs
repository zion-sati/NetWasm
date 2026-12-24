// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.ImplicitThrows;
using static NetWasm.Compiler.Wasm.Tests.ImplicitThrows.ThrowBodies;

namespace NetWasm.Compiler.Wasm.Tests.ImplicitThrows;

public sealed class ImplicitThrowTailScannerTests
{
    private const int Record = 0;
    private const byte I32 = 0x7F;
    private readonly ImplicitThrowTailScanner _scanner = new();

    // Each if sits in a block: one at the body's top level stays whatever it holds (AThrowAtTheBodysTopLevelStays).
    [Fact]
    public void AThrowWhoseIfIsNotOnlyTheThrowStays()
    {
        byte[][] bodies =
        [
            // An else arm.
            InBlock(Get(0), [0x04, 0x40, 0x41, 0x02, 0x10, Throw, 0x00, 0x05, 0x0B]),
            // A value-typed if.
            Body([0x02, I32], Get(0), [0x04, I32, 0x41, 0x02, 0x10, Throw, 0x00, 0x0B], [0x0B]),
            // A tag past the kinds, and none.
            InBlock(Get(0), [0x04, 0x40, 0x41, 0x11, 0x10, Throw, 0x00, 0x0B]),
            InBlock(Get(0), [0x04, 0x40, 0x41, 0x00, 0x10, Throw, 0x00, 0x0B]),
            // Another callee, and a call that returns.
            InBlock(Get(0), [0x04, 0x40, 0x41, 0x02, 0x10, Record, 0x00, 0x0B]),
            InBlock(Get(0), [0x04, 0x40, 0x41, 0x02, 0x10, Throw, 0x0B]),
            InBlock(Get(0), [0x04, 0x40, 0x41, 0x02, 0x10, Throw, 0x00, 0x00, 0x0B]),
            // A tag that is not a constant.
            InBlock(Get(0), [0x04, 0x40, 0x20, 0x00, 0x10, Throw, 0x00, 0x0B]),
            // Legacy exception handling, which the compiler does not write.
            InBlock([0x06, 0x40], Get(0), Tail(2), [0x19, 0x0B]),
        ];
        foreach (var body in bodies)
        {
            Assert.True(_scanner.Scan(body, Throw).Tails.IsEmpty);
        }
    }

    // A check at the body's top level runs once a call, and wasm-opt would turn its br_if into an if around the rest of
    // the body: its throw stays where it is, and a throw in a block after it still folds.
    [Fact]
    public void AThrowAtTheBodysTopLevelStays()
    {
        var body = Body(Get(0), Tail(2), [0x02, 0x40], Get(0), Tail(3), [0x0B], Get(0), Tail(4));

        var scan = _scanner.Scan(body, Throw);

        var tail = Assert.Single(scan.Tails);
        Assert.Equal((15, 1, 3), (tail.Start, tail.Depth, RuntimeExceptionGetters.Tag(tail.Kind)));
        // The calls before it are the top-level throw's, so it is the body's second.
        Assert.Equal(1, tail.Call);
    }

    [Fact]
    public void ACallThatIsNoThrowCountsAndAReferenceToAFunctionDoesNot()
    {
        var scan = _scanner.Scan(Body([0x02, 0x40], [0x10, Record], [0xD2, Record, 0x1A], Get(0), Tail(2), [0x0B]), Throw);

        Assert.Equal(1, Assert.Single(scan.Tails).Call);
        Assert.Equal((1, 19), (scan.CodeStart, scan.LastEnd));
    }

    [Fact]
    public void ReadsEachBranchsLabelsWithTheBlocksOpenAroundIt()
    {
        var scan = _scanner.Scan(Body([0x03, 0x40], [0x0C, 0x00], [0x0D, 0x01], [0x0E, 0x01, 0x00, 0x01], [0xD5, 0x00],
            [0xD6, 0x01], [0x0B], [0x0C, 0x80, 0x01]), Throw);

        Assert.Equal([(0u, 1), (1u, 1), (0u, 1), (1u, 1), (0u, 1), (1u, 1), (128u, 0)],
            scan.Labels.Select(static label => (label.Value, label.Depth)));
        Assert.Equal([false, true, false, true, false, true, true], scan.Labels.Select(static label => label.NamesFunction));
        Assert.Equal(2, scan.Labels[^1].End - scan.Labels[^1].Start);
    }

    [Fact]
    public void AThrowInsideATryTableStaysAndOneAfterItFolds()
    {
        var scan = _scanner.Scan(Body([0x02, 0x40], [0x1F, 0x40, 0x00], Get(0), Tail(2), [0x0B], Get(0), Tail(3), [0x0B]), Throw);

        Assert.Equal(3, RuntimeExceptionGetters.Tag(Assert.Single(scan.Tails).Kind));
    }

    // Legacy exception handling, which the compiler does not write, leaves nothing to fold.
    [Theory]
    [InlineData(new byte[] { 0x06, 0x40, 0x07, 0x00, 0x0B })]
    [InlineData(new byte[] { 0x07, 0x00 })]
    [InlineData(new byte[] { 0x19 })]
    [InlineData(new byte[] { 0x18, 0x00 })]
    [InlineData(new byte[] { 0x09, 0x00 })]
    public void ABodyWithLegacyExceptionHandlingHasNoneToFold(byte[] code) =>
        Assert.Same(ImplicitThrowTailScan.Empty, _scanner.Scan(Body(code), Throw));

    // A throw's tag is a signed number: a negative one is no kind's.
    [Fact]
    public void ANegativeTagIsNoKinds() => Assert.Empty(
        _scanner.Scan(InBlock(Get(0), [0x04, 0x40, 0x41, 0x7F, 0x10, Throw, 0x00, 0x0B]), Throw).Tails);

    [Fact]
    public void ABodyTheCompilerCannotHaveWrittenIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => _scanner.Scan([0x00, 0x0B, 0x01], Throw));
        // An if cut off before its block type, in a block so the scan reads it as a throw's if.
        Assert.Throws<InvalidDataException>(
            () => _scanner.Scan([0x00, 0x02, 0x40, 0x20, 0x00, 0x04], Throw));
        // A branch label longer than a u32's five LEB128 bytes, and a throw's tag longer than an i64's ten.
        Assert.Throws<InvalidDataException>(
            () => _scanner.Scan([0x00, 0x0C, 0x80, 0x80, 0x80, 0x80, 0x80, 0x00, 0x0B], Throw));
        var overlong = Assert.Throws<InvalidDataException>(() => _scanner.Scan(
            [0x00, 0x02, 0x40, 0x04, 0x40, 0x41, .. Enumerable.Repeat((byte)0x80, 10), 0x00, 0x0B, 0x0B], Throw));
        Assert.Equal("A LEB128 is longer than ten bytes.", overlong.Message);
        Assert.Throws<ArgumentNullException>(() => _scanner.Scan(null!, Throw));
    }

    // A body whose code is one block around the parts, then a constant result.
    private static byte[] InBlock(params byte[][] code) => Body([[0x02, 0x40], .. code, [0x0B], Const(1)]);
}
