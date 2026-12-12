// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class EmittedCallSiteReaderTests
{
    // No locals; call 3, global.get 0 and drop, ref.func 4 and drop, call 5, end.
    private static readonly byte[] Body = [0x00, 0x10, 0x03, 0x23, 0x00, 0x1A, 0xD2, 0x04, 0x1A, 0x10, 0x05, 0x0B];

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("scanner", () => new EmittedCallSiteReader(null!));
        var reader = new EmittedCallSiteReader(new WasmIndexOperandScanner());
        Assert.Throws<ArgumentNullException>("body", () => reader.Read(null!, []));
        Assert.Throws<ArgumentNullException>("calls", () => reader.Read(Body, null!));
    }

    [Fact]
    public void ReadsEachCallsSiteInTheBodysOrder() =>
        Assert.Equal([0L, 9L], new EmittedCallSiteReader(new WasmIndexOperandScanner()).Read(Body, [new(3, 0), new(5, 9)]));

    [Fact]
    public void CallsThatNameNoSiteNameNone() =>
        // Not even checked against the body: a function emitted with no site, from calls written as bytes, has none.
        Assert.Empty(new EmittedCallSiteReader(new WasmIndexOperandScanner()).Read(Body, [new(3, 0)]));

    [Theory]
    [InlineData(new uint[] { 3 })]
    [InlineData(new uint[] { 3, 5, 6 })]
    [InlineData(new uint[] { 5, 3 })]
    [InlineData(new uint[] { 3, 4 })]
    public void CallsOtherThanTheBodysAreRejected(uint[] callees)
    {
        var calls = callees.Select(callee => new EmittedCall(callee, 7)).ToArray();

        var error = Assert.Throws<InvalidOperationException>(() =>
            new EmittedCallSiteReader(new WasmIndexOperandScanner()).Read(Body, calls));
        Assert.Contains($"makes 2 calls, but emission recorded {callees.Length}", error.Message, StringComparison.Ordinal);
    }
}
