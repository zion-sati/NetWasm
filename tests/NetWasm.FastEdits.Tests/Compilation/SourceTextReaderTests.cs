// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Tests.Compilation;

public sealed class SourceTextReaderTests
{
    private static SourceText Read(byte[] content, params string[] arguments)
    {
        using var folder = new TestFolder();
        var file = Path.Combine(folder.Root, "a.cs");
        File.WriteAllBytes(file, content);
        return new SourceTextReader().Read(file, CSharpCommandLineParser.Default.Parse(arguments, folder.Root, sdkDirectory: null));
    }

    [Fact]
    public void ReadsUtf8AndUtf16()
    {
        Assert.Equal("// \u00e9", Read(Encoding.UTF8.GetBytes("// \u00e9")).ToString());
        Assert.Equal("// \u00e9", Read([.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes("// \u00e9")]).ToString());
        Assert.Equal("// \u00e9", Read([.. Encoding.Unicode.Preamble, .. Encoding.Unicode.GetBytes("// \u00e9")]).ToString());
    }

    [Fact]
    public void TakesTheProjectsEncodingAndChecksum()
    {
        var text = Read([(byte)'/', (byte)'/', 0xe9], "/codepage:28591", "/checksumalgorithm:SHA256");

        Assert.Equal("//\u00e9", text.ToString());
        Assert.Equal(SourceHashAlgorithm.Sha256, text.ChecksumAlgorithm);
    }

    [Theory]
    [InlineData((byte)'/', (byte)'/', (byte)0xe9)]
    [InlineData((byte)'a', (byte)0, (byte)0, (byte)0, (byte)'b')]
    public void LeavesTheRestToABuild(params byte[] content) =>
        Assert.EndsWith("is not a text in UTF-8 or UTF-16.", Assert.Throws<BuildNeededException>(() => Read(content)).Message, StringComparison.Ordinal);
}
