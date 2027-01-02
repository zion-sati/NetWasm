// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Security.Cryptography;
using System.Text.Json;
using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

public sealed class NameDigestArtifactWriterTests
{
    private readonly RecordingFiles _files = new();

    // Whoever finds the file finds the names that it is about.
    [Fact]
    public void AnEditsNamesAreNamedAfterTheyAreWritten()
    {
        Writer().Write(Request("names.json") with { TypeSymbolsPath = "types", MethodSymbolsPath = "methods" });

        Assert.Equal(["artifacts", "text:names.json"], _files.Operations);
        Assert.Equal(new(new(3, Sha([1, 2, 3])), new(1, Sha([4]))), Written());
    }

    [Fact]
    public void NamesThatAreNotWrittenHaveNoDigest()
    {
        Writer().Write(Request("names.json"));

        Assert.Equal(new(null, null), Written());
    }

    [Fact]
    public void ABuildHasNoSuchFile()
    {
        Writer().Write(Request(null) with { TypeSymbolsPath = "types", MethodSymbolsPath = "methods" });

        Assert.Equal(["artifacts"], _files.Operations);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>("artifacts", () => new NameDigestArtifactWriter(null!, new CompilerSymbolSidecarSelector(), _files));
        Assert.Throws<ArgumentNullException>("symbols", () => new NameDigestArtifactWriter(new Artifacts(_files), null!, _files));
        Assert.Throws<ArgumentNullException>("textFiles", () => new NameDigestArtifactWriter(new Artifacts(_files), new CompilerSymbolSidecarSelector(), null!));
        Assert.Throws<ArgumentNullException>("request", () => Writer().Write(null!));
    }

    private static string Sha(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static CompilerArtifactWriteRequest Request(string? path) => new(
        CliTestData.Compilation(methodSymbols: new(SymbolSidecarKind.Method, [4])) with { TypeSymbols = new(SymbolSidecarKind.Type, [1, 2, 3]) }, "out/app.wasm", "out/app.callbacks.o")
    { NameDigestsPath = path };

    private NameDigests? Written() => JsonSerializer.Deserialize(Assert.Single(_files.TextWrites).Content, LoadedCompilerJsonContext.Default.NameDigests);

    private NameDigestArtifactWriter Writer() => new(new Artifacts(_files), new CompilerSymbolSidecarSelector(), _files);

    private sealed class Artifacts(RecordingFiles files) : ICompilerArtifactWriter
    {
        public void Write(CompilerArtifactWriteRequest request) => files.Operations.Add("artifacts");
    }
}
