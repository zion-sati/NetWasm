// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Tests.TestSupport;

namespace NetWasm.Compiler.Cli.Tests;

public sealed class NwcArgumentReaderTests
{
    private static readonly HashSet<string> Known = ["out", "r", "jsexportboundary"];

    [Fact]
    public void ReadsEveryCscOptionForm()
    {
        var read = Reader(new InMemoryTextFiles()).Read(
            ["-out:a.wasm", "/OUT:b.wasm", "-R:C:/lib/x.dll", "-jsexportboundary+", "-JsExportBoundary-",
                "-jsexportboundary", "App.dll", "/abs/path/Other.dll", "-"],
            Known);

        Assert.Equal(
            [
                new NwcOption("out", "a.wasm", "-out:a.wasm"),
                new NwcOption("out", "b.wasm", "/OUT:b.wasm"),
                new NwcOption("r", "C:/lib/x.dll", "-R:C:/lib/x.dll"),
                new NwcOption("jsexportboundary", "+", "-jsexportboundary+"),
                new NwcOption("jsexportboundary", "-", "-JsExportBoundary-"),
                new NwcOption("jsexportboundary", null, "-jsexportboundary"),
            ],
            read.Options);
        Assert.Equal(["App.dll", "/abs/path/Other.dll", "-"], read.Inputs);
        Assert.Empty(read.Errors);
    }

    [Fact]
    public void EveryCommandTakesTheCommonOptions()
    {
        var read = Reader(new InMemoryTextFiles()).Read(["-nologo", "/help", "-?"], new HashSet<string>());

        Assert.Equal(["nologo", "help", "?"], read.Options.Select(option => option.Name));
        Assert.Empty(read.Errors);
    }

    [Fact]
    public void ReportsEveryUnrecognizedOptionAndKeepsReading()
    {
        var read = Reader(new InMemoryTextFiles()).Read(
            ["-unknown", "App.dll", "-also:1", "-+", "-out:a.wasm"],
            Known);

        Assert.Equal(
            ["unrecognized option '-unknown'", "unrecognized option '-also:1'", "unrecognized option '-+'"],
            read.Errors);
        Assert.Equal(["App.dll"], read.Inputs);
        Assert.Equal("a.wasm", Assert.Single(read.Options).Value);
    }

    [Fact]
    public void ExpandsResponseFilesInPlace()
    {
        var files = new InMemoryTextFiles(new()
        {
            ["build.rsp"] = """
                # A comment line, then a blank one

                -out:"bin/my app.wasm"  "My App.dll"
                  -r:first.dll ""
                """.Replace("\n", "\r\n", StringComparison.Ordinal),
        });

        var read = Reader(files).Read(["-jsexportboundary", "@build.rsp", "-r:last.dll"], Known);

        Assert.Equal(["build.rsp"], files.Reads);
        Assert.Equal(
            ["-jsexportboundary", "-out:\"bin/my app.wasm\"", "-r:first.dll", "-r:last.dll"],
            read.Options.Select(option => option.Spelling));
        Assert.Equal("bin/my app.wasm", new NwcOptionValues(read).Single("out"));
        Assert.Equal(["My App.dll", ""], read.Inputs);
        Assert.Empty(read.Errors);
    }

    [Theory]
    [InlineData(@"-out:C:\obj\app.wasm", @"C:\obj\app.wasm")]
    [InlineData(@"-out:""C:\my obj\\""", @"C:\my obj\")]
    [InlineData(@"-out:""say \""hi\"".wasm""", @"say ""hi"".wasm")]
    [InlineData(@"-out:a\\\""b", @"a\""b")]
    [InlineData(@"-out:trailing\", @"trailing\")]
    public void ReadsBackslashesAndQuotesAsCscDoes(string line, string value)
    {
        var files = new InMemoryTextFiles(new() { ["build.rsp"] = line });

        var read = Reader(files).Read(["@build.rsp"], Known);

        Assert.Empty(read.Errors);
        Assert.Equal(value, new NwcOptionValues(read).Single("out"));
    }

    [Fact]
    public void AQuotedSeparatorStaysInsideOneReference()
    {
        var files = new InMemoryTextFiles(new()
        {
            ["build.rsp"] = """
                -r:"lib/NetWasm,Version=v0.1/A.dll";b.dll,"c d.dll"
                -r:"say \"hi\";.dll",,e.dll
                """,
        });

        var read = Reader(files).Read(["@build.rsp", "-r:f.dll;g.dll"], Known);

        Assert.Equal(
            ["lib/NetWasm,Version=v0.1/A.dll", "b.dll", "c d.dll", "say \"hi\";.dll", "e.dll", "f.dll", "g.dll"],
            new NwcOptionValues(read).List("r"));
    }

    [Fact]
    public void ReportsResponseFileFaultsAndReadsTheRest()
    {
        var files = new InMemoryTextFiles(new()
        {
            ["outer.rsp"] = "@inner.rsp\n-out:\"unterminated\n-r:kept.dll\n",
        });

        var read = Reader(files).Read(["@", "@missing.rsp", "@outer.rsp"], Known);

        Assert.Equal(
            [
                "'@' must name a response file",
                "cannot read response file 'missing.rsp': Could not find file 'missing.rsp'.",
                "a response file cannot name another response file: '@inner.rsp'",
                "a response file line has an unterminated quote: -out:\"unterminated",
            ],
            read.Errors);
        Assert.Equal("kept.dll", Assert.Single(read.Options).Value);
        Assert.Equal(["missing.rsp", "outer.rsp"], files.Reads);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var reader = Reader(new InMemoryTextFiles());

        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, Known));
        Assert.Throws<ArgumentNullException>(() => reader.Read([], null!));
        Assert.Throws<ArgumentNullException>(() => new NwcArgumentReader(null!));
    }

    private static NwcArgumentReader Reader(ITextFileReader files) => new(new NwcResponseFileReader(files));
}
