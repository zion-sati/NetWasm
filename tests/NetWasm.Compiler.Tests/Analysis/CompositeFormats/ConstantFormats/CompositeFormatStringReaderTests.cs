// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats.FormatFixtures;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats.ConstantFormats;

public sealed class CompositeFormatStringReaderTests
{
    private readonly CompositeFormatStringReader _reader = new();

    private static CompositeFormatSources One => new(0, [new(2, 1, 2)], []);

    private ConstantFormat? Read(string format, bool keys = false)
    {
        var scan = Scan([2], Text(format, 0), Null(1), Op(CilOperation.Call, 2), Op(CilOperation.Pop, 1),
            Op(CilOperation.Return, 0));
        return _reader.Read(scan, 2, new(1, false, Keys: keys), One);
    }

    [Fact]
    public void AConstantFormatIsEncoded()
    {
        Assert.True(CompositeFormatParser.TryParse("a {0:X2}", out _, out var item, out var other, out var encoded));

        Assert.Equal(new ConstantFormat(0, encoded!, item, other), Read("a {0:X2}"));
    }

    [Fact]
    public void AKeyIsWrittenBeforeItsArgumentsItsBracesAsText()
    {
        Assert.True(CompositeFormatParser.TryParse("{{k}}, {0}", out _, out _, out _, out var encoded));

        Assert.Equal(encoded, Read("{k}", keys: true)!.Encoded);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{1}")]
    [InlineData("{0,5000}")]
    public void AFormatThatCannotBeEncodedForTheArgumentsIsLeftAlone(string format) => Assert.Null(Read(format));

    [Fact]
    public void AFormatThatIsNoConstantIsLeftAlone()
    {
        var scan = Scan([2], (CilOperation.LoadArgument, new CilOperand.Index(0), 0), Null(1), Op(CilOperation.Call, 2),
            Op(CilOperation.Pop, 1), Op(CilOperation.Return, 0));

        Assert.Null(_reader.Read(scan, 2, new(1, false), One));
        Assert.Null(_reader.Read(scan, 2, new(1, false), One with { FormatSlot = 7 }));
    }

    [Fact]
    public void AFormatSomethingElseAlsoReadsIsLeftAlone()
    {
        // The path that throws reads the string too.
        var scan = Scan([6], Text("{0}", 0), (CilOperation.LoadArgument, new CilOperand.Index(0), 1),
            Jump(CilOperation.BranchIfTrue, 5, 2), Null(1), Op(CilOperation.Throw, 2), Null(1), Op(CilOperation.Call, 2),
            Op(CilOperation.Pop, 1), Op(CilOperation.Return, 0));

        Assert.Null(_reader.Read(scan, 6, new(1, false), new(0, [new(6, 1, 6)], [])));
    }
}
