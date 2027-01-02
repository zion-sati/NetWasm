// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.CallReplacements;

namespace NetWasm.Compiler.Metadata.Tests.CallReplacements;

public sealed class CallReplacementListTests
{
    private const string Header = "netwasm-call-replacements 1\n";
    private const string Version = "00000000-0000-0000-0000-000000000001";
    private static readonly CallReplacement First = new(new("My App", Guid.NewGuid(), 0x06000001), 0, new("Better", Guid.NewGuid(), 0x06000fff));
    private static readonly CallReplacement Second = new(new("Lib", Guid.NewGuid(), 0x06000002), 0xabcd, First.Target);

    private readonly CallReplacementListReader _reader = new();

    [Fact]
    public void ReadsWhatTheWriterWrote()
    {
        var text = new CallReplacementListWriter().Write([First, Second]);

        Assert.StartsWith(Header, text, StringComparison.Ordinal);
        Assert.Equal([First, Second], _reader.Read(text, "calls.txt"));
    }

    [Theory]
    [InlineData("netwasm-call-replacements 1")]
    [InlineData("netwasm-call-replacements 1\r\n")]
    public void ReadsAListOfNothing(string text) => Assert.Empty(_reader.Read(text, "calls.txt"));

    [Theory]
    [InlineData("")]
    [InlineData("netwasm-call-replacements 2\n")]
    public void RejectsAnotherFormat(string text) => Assert.Equal(
        "call replacement list 'calls.txt': line 1 must be 'netwasm-call-replacements 1'", Failure(text));

    [Theory]
    [InlineData("")]
    [InlineData("A\t" + Version + "\t06000001\t0\tB\t" + Version)]
    [InlineData("A\t" + Version + "\t06000001\t0\tB\t" + Version + "\t06000002\tmore")]
    [InlineData("\t" + Version + "\t06000001\t0\tB\t" + Version + "\t06000002")]
    [InlineData("A\t1\t06000001\t0\tB\t" + Version + "\t06000002")]
    [InlineData("A\t" + Version + "\tzz\t0\tB\t" + Version + "\t06000002")]
    [InlineData("A\t" + Version + "\t06000001\tffffffff\tB\t" + Version + "\t06000002")]
    [InlineData("A\t" + Version + "\t06000001\t0\t\t" + Version + "\t06000002")]
    public void RejectsAMalformedLine(string line) => Assert.Equal(
        "call replacement list 'calls.txt': line 2 is not a call replacement", Failure(Header + line + "\n"));

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => _reader.Read(null!, "calls.txt"));
        Assert.Throws<ArgumentNullException>(() => _reader.Read("", null!));
        Assert.Throws<ArgumentNullException>(() => new CallReplacementListWriter().Write(null!));
    }

    private string Failure(string text)
    {
        var error = Assert.Throws<CompilerException>(() => _reader.Read(text, "calls.txt"));
        Assert.Equal(DiagnosticCode.InvalidCallReplacement, error.Diagnostic.Code);
        return error.Diagnostic.Message;
    }
}
