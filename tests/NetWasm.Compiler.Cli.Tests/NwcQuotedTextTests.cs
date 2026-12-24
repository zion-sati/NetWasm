// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Cli.Tests;

public sealed class NwcQuotedTextTests
{
    [Theory]
    [InlineData(@"plain\text", @"plain\text")]
    [InlineData(@"""a b\\""", @"a b\")]
    [InlineData(@"\\""x\\""", @"\x\")]
    [InlineData(@"\""x", @"""x")]
    [InlineData(@"end\\", @"end\\")]
    public void UnquotesAsCscDoes(string text, string value) => Assert.Equal(value, NwcQuotedText.Unquote(text));

    [Fact]
    public void SplitsAtSpacesOutsideQuotes()
    {
        Assert.Equal(["a", "\"b c\"", "d"], NwcQuotedText.Split("a  \"b c\"\td"));
        Assert.Null(NwcQuotedText.Split("a \"b"));
    }

    [Fact]
    public void SplitsAListAtSeparatorsOutsideQuotesAndDropsEmptyEntries() =>
        Assert.Equal(["a,b", "c", "d"], NwcQuotedText.SplitList("\"a,b\",,c;d;"));
}
