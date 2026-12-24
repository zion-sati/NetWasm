// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.NativeInterop;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

// The checks that come before the first write, over a fake of the native callback support check.
public sealed class CompilerArtifactValidatorTests
{
    private readonly CallbackSupportChecks _checks = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new CompilerArtifactValidator(null!));
        Assert.Throws<ArgumentNullException>(() => Validator().Validate(null!));
    }

    [Fact]
    public void ARequestWithEveryOutputPathDistinctIsAcceptedAndItsCallbackSupportChecked()
    {
        var support = CliTestData.CallbackSupport(WasmValueType.I32);
        var request = new CompilerArtifactWriteRequest(CliTestData.Compilation(nativeCallbackSupport: support), "app.wasm", "app.callbacks.o")
        {
            RuntimeLayoutPath = "layout.json",
            InteropManifestPath = "interop.json",
            CompilerMetadataPath = "metadata.json",
            TypeSymbolsPath = "app.wasm.type-symbols",
            MethodSymbolsPath = "app.wasm.method-symbols",
        };

        Validator().Validate(request);

        Assert.Same(support, Assert.Single(_checks.Seen));
    }

    [Fact]
    public void ARequestWithoutCallbackSupportAsksTheCheckAboutNone()
    {
        Validator().Validate(new(CliTestData.Compilation(), "app.wasm", "app.callbacks.o"));

        Assert.Null(Assert.Single(_checks.Seen));
    }

    [Fact]
    public void UninitializedNativeImportFactsAreRejectedBeforeTheCallbackSupportIsChecked()
    {
        var request = new CompilerArtifactWriteRequest(CliTestData.Compilation() with { NativeImports = default }, "app.wasm", "app.callbacks.o");

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(request));

        Assert.Equal("The compiler native import facts are uninitialized.", failure.Message);
        Assert.Empty(_checks.Seen);
    }

    [Fact]
    public void AFailedCallbackSupportCheckStopsTheRest()
    {
        _checks.Failure = new InvalidOperationException("callback support is invalid");
        var support = CliTestData.CallbackSupport(WasmValueType.I32);
        var request = new CompilerArtifactWriteRequest(CliTestData.Compilation(nativeCallbackSupport: support), "app.wasm", "app.callbacks.o");

        var failure = Assert.Throws<InvalidOperationException>(() => Validator().Validate(request));

        Assert.Equal("callback support is invalid", failure.Message);
    }

    [Fact]
    public void CallbackSupportWithoutARuntimeLayoutIsRejected()
    {
        var support = CliTestData.CallbackSupport(WasmValueType.I32);
        var request = new CompilerArtifactWriteRequest(CliTestData.Compilation(nativeCallbackSupport: support), "app.wasm", "app.callbacks.o");

        var failure = Assert.Throws<CompilerException>(() => Validator().Validate(request));

        Assert.Equal("NW1000: native callbacks require -runtimelayout", failure.Message);
    }

    [Theory]
    [InlineData("APP.WASM", null, null, null, null)]
    [InlineData(null, "App.Callbacks.O", null, null, null)]
    [InlineData(null, null, "app.wasm", null, null)]
    [InlineData(null, null, null, "app.callbacks.o", null)]
    [InlineData(null, null, null, null, "APP.callbacks.O")]
    public void OutputsThatDifferOnlyByCaseAreRejected(
        string? layoutPath, string? interopPath, string? metadataPath, string? typeSymbolsPath, string? methodSymbolsPath)
    {
        var request = new CompilerArtifactWriteRequest(CliTestData.Compilation(), "app.wasm", "app.callbacks.o")
        {
            RuntimeLayoutPath = layoutPath,
            InteropManifestPath = interopPath,
            CompilerMetadataPath = metadataPath,
            TypeSymbolsPath = typeSymbolsPath,
            MethodSymbolsPath = methodSymbolsPath,
        };

        var failure = Assert.Throws<CompilerException>(() => Validator().Validate(request));

        Assert.Equal("NW1000: compiler output and sidecar paths must be distinct", failure.Message);
    }

    private CompilerArtifactValidator Validator() => new(_checks);

    private sealed class CallbackSupportChecks : INativeCallbackSupportArtifactValidator
    {
        public List<WasmNativeCallbackSupportArtifact?> Seen { get; } = [];

        public Exception? Failure { get; set; }

        public void Validate(WasmNativeCallbackSupportArtifact? support)
        {
            Seen.Add(support);
            if (Failure is not null) throw Failure;
        }
    }
}
