// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Symbols;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

public sealed class CompilerSymbolSidecarSelectorTests
{
    private readonly CompilerSymbolSidecarSelector _selector = new();

    [Fact]
    public void RejectsAMissingRequest() => Assert.Throws<ArgumentNullException>(() => _selector.Select(null!));

    [Fact]
    public void NoSymbolsPathSelectsNothingEvenWhenTheCompilationHasSymbols()
    {
        var compilation = CliTestData.Compilation(methodSymbols: new SymbolSidecarArtifact(SymbolSidecarKind.Method, [7])) with
        {
            TypeSymbols = new SymbolSidecarArtifact(SymbolSidecarKind.Type, [1]),
        };

        var selected = _selector.Select(new(compilation, "app.wasm", "app.callbacks.o"));

        Assert.Null(selected.Type);
        Assert.Null(selected.Method);
    }

    [Fact]
    public void EachPathSelectsItsSidecarWithThatPath()
    {
        var type = new SymbolSidecarArtifact(SymbolSidecarKind.Type, [1, 2, 3]);
        var method = new SymbolSidecarArtifact(SymbolSidecarKind.Method, [7, 8]);
        var compilation = CliTestData.Compilation(methodSymbols: method) with { TypeSymbols = type };

        var selected = _selector.Select(new(compilation, "app.wasm", "app.callbacks.o")
        {
            TypeSymbolsPath = "app.wasm.type-symbols",
            MethodSymbolsPath = "app.wasm.method-symbols",
        });

        Assert.Equal(new CompilerSymbolSidecar("app.wasm.type-symbols", type), selected.Type);
        Assert.Equal(new CompilerSymbolSidecar("app.wasm.method-symbols", method), selected.Method);
    }

    [Fact]
    public void ATypeSymbolsPathTheCompileDidNotProduceIsRejected()
    {
        var request = new CompilerArtifactWriteRequest(CliTestData.Compilation(), "app.wasm", "app.callbacks.o") { TypeSymbolsPath = "t" };

        var failure = Assert.Throws<InvalidOperationException>(() => _selector.Select(request));

        Assert.Equal("the compile did not produce its type-symbols sidecar", failure.Message);
    }

    [Fact]
    public void AMethodSymbolsPathTheCompileDidNotProduceIsRejected()
    {
        var request = new CompilerArtifactWriteRequest(CliTestData.Compilation(), "app.wasm", "app.callbacks.o") { MethodSymbolsPath = "m" };

        var failure = Assert.Throws<InvalidOperationException>(() => _selector.Select(request));

        Assert.Equal("stack-trace instrumentation did not produce its method-symbols sidecar", failure.Message);
    }
}
