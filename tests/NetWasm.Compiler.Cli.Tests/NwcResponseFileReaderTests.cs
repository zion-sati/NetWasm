// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Tests.TestSupport;

namespace NetWasm.Compiler.Cli.Tests;

public sealed class NwcResponseFileReaderTests
{
    [Fact]
    public void ReadsEachLinesArgumentsWithTheirQuotes()
    {
        var files = new InMemoryTextFiles(new() { ["build.rsp"] = "# comment\r\n\r\n  -out:\"a b.wasm\"\t App.dll \r\n" });

        var read = new NwcResponseFileReader(files).Read("build.rsp");

        Assert.Equal(["-out:\"a b.wasm\"", "App.dll"], read.Arguments);
        Assert.Empty(read.Errors);
        Assert.Equal(["build.rsp"], files.Reads);
    }

    [Fact]
    public void ReportsItsFaultsInLineOrderAndKeepsTheRest()
    {
        var files = new InMemoryTextFiles(new() { ["outer.rsp"] = "@inner.rsp a.dll\n\"open\nb.dll" });
        var reader = new NwcResponseFileReader(files);

        var read = reader.Read("outer.rsp");

        Assert.Equal(["a.dll", "b.dll"], read.Arguments);
        Assert.Equal(
            ["a response file cannot name another response file: '@inner.rsp'",
                "a response file line has an unterminated quote: \"open"],
            read.Errors);
        Assert.Equal("'@' must name a response file", Assert.Single(reader.Read("").Errors));
        Assert.Equal("cannot read response file 'missing.rsp': Could not find file 'missing.rsp'.",
            Assert.Single(reader.Read("missing.rsp").Errors));
    }

    [Fact]
    public void ReportsAResponseFileItCannotAccess()
    {
        var read = new NwcResponseFileReader(new ThrowingTextFiles(new UnauthorizedAccessException("Access denied."))).Read("locked.rsp");

        Assert.Equal("cannot read response file 'locked.rsp': Access denied.", Assert.Single(read.Errors));
    }

    [Fact]
    public void PropagatesAnyOtherResponseFileFailure()
    {
        var failure = new InvalidOperationException("reader failure");

        var actual = Assert.Throws<InvalidOperationException>(() =>
            new NwcResponseFileReader(new ThrowingTextFiles(failure)).Read("build.rsp"));

        Assert.Same(failure, actual);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new NwcResponseFileReader(null!));
        Assert.Throws<ArgumentNullException>(() => new NwcResponseFileReader(new InMemoryTextFiles()).Read(null!));
    }

    private sealed class ThrowingTextFiles(Exception failure) : ITextFileReader
    {
        public string Read(string path) => throw failure;
    }
}
