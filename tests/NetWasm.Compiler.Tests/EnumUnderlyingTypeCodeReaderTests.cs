// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests;

// The code a runtime descriptor names an enum's underlying integer type by.
public sealed class EnumUnderlyingTypeCodeReaderTests
{
    private readonly EnumUnderlyingTypeCodeReader _reader = new();

    [Theory]
    [InlineData("i1", 1)]
    [InlineData("u1", 2)]
    [InlineData("i2", 3)]
    [InlineData("u2", 4)]
    [InlineData("i4", 5)]
    [InlineData("u4", 6)]
    [InlineData("i8", 7)]
    [InlineData("u8", 8)]
    [InlineData("char", 9)]
    public void EachIntegerTypeHasItsCode(string name, int expected) =>
        Assert.Equal(expected, _reader.Read(CliTypeIdentity.Primitive(name, CliValueKind.I4)));

    [Fact]
    public void AnyOtherTypeIsRejectedByName()
    {
        var failure = Assert.Throws<CompilerException>(() => _reader.Read(CliTypeIdentity.Primitive("f4", CliValueKind.F4)));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, failure.Diagnostic.Code);
        Assert.Contains("primitive:f4", failure.Message);
    }

    [Fact]
    public void ANullTypeIsRejected() =>
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!));
}
