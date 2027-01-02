// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.HotReload;

public sealed class StaticImageReaderTests
{
    private static readonly IStaticImageReader Reader = StaticImageReaderFactory.Create();

    // Later segments write over earlier ones, as an engine applies them.
    [Theory]
    [InlineData(0x41)]
    [InlineData(0x42)]
    public void TheDataIsWhereAnEngineLeavesIt(byte constant) => Assert.Equal([0, 1, 9, 8, 0, 0],
        Reader.Read(Program([0, constant, 1, 0x0b, 3, 1, 2, 3], [0, constant, 2, 0x0b, 2, 9, 8]), 6));

    [Fact]
    public void AnAddressTakesSeveralBytes()
    {
        var image = Reader.Read(Program([0, 0x41, 0xc0, 0x01, 0x0b, 1, 7]), 200);

        Assert.Equal(192, Array.IndexOf(image, (byte)7));
    }

    [Theory]
    [InlineData(new byte[] { 1, 1, 5 }, "constant addresses")]
    [InlineData(new byte[] { 0, 0x23, 0, 0x0b, 1, 5 }, "constant addresses")]
    [InlineData(new byte[] { 0, 0x41, 1, 0x41, 1, 0x6a, 0x0b, 1, 5 }, "constant addresses")]
    [InlineData(new byte[] { 0, 0x41, 3, 0x0b, 2, 5, 6 }, "ends after its static data")]
    [InlineData(new byte[] { 0, 0x41, 0x7f, 0x0b, 1, 5 }, "ends after its static data")]
    [InlineData(new byte[] { 0, 0x42, 0x80, 0x80, 0x80, 0x80, 0x10, 0x0b, 1, 5 }, "ends after its static data")]
    [InlineData(new byte[] { 0, 0x42, 0x80, 0x80, 0x80, 0x80, 0x80, 0x01, 0x0b, 1, 5 }, "constant addresses")]
    public void DataElsewhereIsRefused(byte[] segment, string reason) =>
        Assert.Contains(reason, Assert.Throws<CompilerException>(() => Reader.Read(Program(segment), 4)).Diagnostic.Message, StringComparison.Ordinal);

    [Fact]
    public void ItsArgumentsAreChecked()
    {
        Assert.Throws<ArgumentNullException>("application", () => Reader.Read(null!, 1));
        Assert.Throws<ArgumentOutOfRangeException>("size", () => Reader.Read(Module(), -1));
    }

    private static byte[] Program(params byte[][] segments) => Module(Section(5, Vec(Limits(1))), Section(11, Vec(segments)));
}
