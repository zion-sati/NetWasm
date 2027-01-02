// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission.NativeInterop;

namespace NetWasm.Compiler.Cli.Tests;

public sealed class CompilerArtifactWriterComposedTests
{
    [Fact]
    public void WritesEveryRequestedSidecarThenTheModule()
    {
        var files = new RecordingFiles();
        var compilation = CliTestData.Compilation(
            methodSymbols: new SymbolSidecarArtifact(SymbolSidecarKind.Method, [7, 8]),
            entryPoint: new(ManagedExecutableParameterShape.StringArray, ManagedExecutableReturnShape.ExitCode),
            runtimeFeatures: [NetWasmRuntimeFeatureIds.LocalTime, NetWasmRuntimeFeatureIds.EphemeronHandles],
            functionImports: [new("host", "call", WasmFunctionType.Create(CliValueKind.I4, CliValueKind.ManagedAddress))],
            nativeImports:
            [
                new("mule", "compute", [WasmValueType.I32, WasmValueType.I64, WasmValueType.F32], WasmValueType.F64),
                new("__Internal", "reset", [], null),
            ]) with
        {
            TypeSymbols = new SymbolSidecarArtifact(SymbolSidecarKind.Type, [1, 2, 3]),
        };

        CreateWriter(files).Write(new(compilation, "app.wasm", "app.callbacks.o")
        {
            RuntimeLayoutPath = "layout.json",
            InteropManifestPath = "interop.json",
            CompilerMetadataPath = "metadata.json",
            TypeSymbolsPath = "app.wasm.type-symbols",
            MethodSymbolsPath = "app.wasm.method-symbols",
        });

        Assert.Equal(
            ["delete:app.callbacks.o", "text:layout.json", "text:interop.json", "binary:app.wasm.type-symbols",
                "text:metadata.json", "binary:app.wasm.method-symbols",
                "delete:app.wasm.lazy-pieces.json", "delete:app.wasm.load.wasm", "binary:app.wasm"],
            files.Operations);
        Assert.Equal(compilation.CoreModule, files.BinaryWrites[^1].Content);
        Assert.Equal([1, 2, 3], files.BinaryWrites[0].Content);
        Assert.Equal([7, 8], files.BinaryWrites[1].Content);
        Assert.All(files.TextWrites, write => Assert.DoesNotContain('\r', write.Content));
        Assert.All(files.TextWrites, write => Assert.Contains('\n', write.Content));
        using var layout = Json(files, "layout.json");
        Assert.Equal(3, layout.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("wasm32", layout.RootElement.GetProperty("target").GetString());
        Assert.Equal(65_537, layout.RootElement.GetProperty("applicationStaticDataEnd").GetInt32());
        Assert.Equal(
            ["ephemeron-handles", "local-time"],
            layout.RootElement.GetProperty("runtimeFeatures").EnumerateArray().Select(value => value.GetString()));
        var entryPoint = layout.RootElement.GetProperty("managedExecutableEntryPoint");
        Assert.Equal("stringArray", entryPoint.GetProperty("parameterShape").GetString());
        Assert.Equal("exitCode", entryPoint.GetProperty("returnShape").GetString());
        var nativeImports = layout.RootElement.GetProperty("nativeImports");
        Assert.Equal("mule", nativeImports[0].GetProperty("libraryName").GetString());
        Assert.Equal("compute", nativeImports[0].GetProperty("entryPoint").GetString());
        Assert.Equal(
            ["i32", "i64", "f32"],
            nativeImports[0].GetProperty("parameters").EnumerateArray().Select(value => value.GetString()));
        Assert.Equal("f64", nativeImports[0].GetProperty("returnType").GetString());
        Assert.Empty(nativeImports[1].GetProperty("parameters").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, nativeImports[1].GetProperty("returnType").ValueKind);
        Assert.Empty(layout.RootElement.GetProperty("importModules").EnumerateArray());
        Assert.False(layout.RootElement.TryGetProperty("nativeCallbackSupport", out _));
        using var interop = Json(files, "interop.json");
        Assert.Equal(1, interop.RootElement.GetProperty("version").GetInt32());
        Assert.Equal("wasm32", interop.RootElement.GetProperty("target").GetString());
        using var metadata = Json(files, "metadata.json");
        Assert.Equal(1, metadata.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(
            ["ephemeron-handles", "local-time"],
            metadata.RootElement.GetProperty("runtimeFeatures").EnumerateArray().Select(value => value.GetString()));
        var functionImport = Assert.Single(metadata.RootElement.GetProperty("functionImports").EnumerateArray());
        Assert.Equal("host", functionImport.GetProperty("module").GetString());
        Assert.Equal("call", functionImport.GetProperty("name").GetString());
        Assert.Equal(
            "managedAddress",
            Assert.Single(functionImport.GetProperty("parameters").EnumerateArray()).GetString());
        Assert.Equal("i4", functionImport.GetProperty("result").GetString());
    }

    [Fact]
    public void WritesOnlyTheModuleWhenNoSidecarIsRequested()
    {
        var files = new RecordingFiles();

        CreateWriter(files).Write(new(CliTestData.Compilation(), "app.wasm", "app.callbacks.o"));

        // Without pieces a stale piece list is removed, so the raw link never links pieces a later compile did not cut. Nor does a
        // whole module need what an earlier one lacked.
        Assert.Equal(["delete:app.callbacks.o", "delete:app.wasm.lazy-pieces.json", "delete:app.wasm.load.wasm", "binary:app.wasm"], files.Operations);
    }

    // Code splitting: each piece beside the core module, then their list, then the module.
    [Fact]
    public void WritesEachPieceAndTheirListBeforeTheModule()
    {
        var files = new RecordingFiles();
        var compilation = CliTestData.Compilation() with
        {
            Pieces = [new("editor", 0, [0, 97, 115, 109], 3), new("reports", 1, [0, 97, 115, 109], 2) { KeptFunctionCount = 4 }],
        };

        CreateWriter(files).Write(new(compilation, "out/app.wasm", "out/app.callbacks.o"));

        var editor = Path.Combine(Path.GetFullPath("out"), "app.editor.piece.wasm");
        var reports = Path.Combine(Path.GetFullPath("out"), "app.reports.piece.wasm");
        Assert.Equal(["delete:out/app.callbacks.o", "binary:" + editor, "binary:" + reports,
            "text:out/app.wasm.lazy-pieces.json", "delete:out/app.wasm.load.wasm", "binary:out/app.wasm"], files.Operations);
        var list = Json(files, "out/app.wasm.lazy-pieces.json").RootElement;
        Assert.Equal(1, list.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(["editor:0:app.editor.piece.wasm:3:0", "reports:1:app.reports.piece.wasm:2:4"],
            list.GetProperty("pieces").EnumerateArray().Select(piece =>
                $"{piece.GetProperty("name").GetString()}:{piece.GetProperty("number").GetInt32()}:" +
                $"{piece.GetProperty("fileName").GetString()}:{piece.GetProperty("functions").GetInt32()}:" +
                $"{piece.GetProperty("keptFunctions").GetInt32()}"));
    }

    [Fact]
    public void WritesEmptyListsForAbsentFacts()
    {
        var files = new RecordingFiles();
        var compilation = CliTestData.Compilation() with { RuntimeFeatures = default, FunctionImports = default };

        CreateWriter(files).Write(new(compilation, "app.wasm", "app.callbacks.o")
        {
            RuntimeLayoutPath = "layout.json",
            CompilerMetadataPath = "metadata.json",
        });

        using var layout = Json(files, "layout.json");
        Assert.Empty(layout.RootElement.GetProperty("runtimeFeatures").EnumerateArray());
        Assert.Empty(layout.RootElement.GetProperty("nativeImports").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, layout.RootElement.GetProperty("managedExecutableEntryPoint").ValueKind);
        using var metadata = Json(files, "metadata.json");
        Assert.Empty(metadata.RootElement.GetProperty("runtimeFeatures").EnumerateArray());
        Assert.Empty(metadata.RootElement.GetProperty("functionImports").EnumerateArray());
    }

    [Theory]
    [InlineData(WasmValueType.I32, "wasm32", "i32")]
    [InlineData(WasmValueType.I64, "wasm64", "i64")]
    public void WritesNativeCallbackSupportBeforeTheLayoutThatNamesIt(
        WasmValueType address, string target, string addressName)
    {
        var files = new RecordingFiles();
        var support = CliTestData.CallbackSupport(address, returnType: null) with
        {
            TemporaryRuntimeExports = ["callback_address", "netwasm_calli_ii"],
            Trampolines = ["netwasm_calli_ii"],
            AskingTrampolines = ["netwasm_calli_ii"],
        };

        CreateWriter(files).Write(new(
            CliTestData.Compilation(target, nativeCallbackSupport: support),
            "out/app.wasm",
            "out/app.callbacks.o")
        {
            RuntimeLayoutPath = "layout.json",
        });

        Assert.Equal(["binary:out/app.callbacks.o", "text:layout.json", "delete:out/app.wasm.lazy-pieces.json",
            "delete:out/app.wasm.load.wasm", "binary:out/app.wasm"], files.Operations);
        Assert.Equal(support.ObjectBytes, files.BinaryWrites[0].Content);
        using var layout = Json(files, "layout.json");
        Assert.Equal(4, layout.RootElement.GetProperty("schemaVersion").GetInt32());
        var callbacks = layout.RootElement.GetProperty("nativeCallbackSupport");
        Assert.Equal("app.callbacks.o", callbacks.GetProperty("fileName").GetString());
        Assert.Equal(support.Sha256, callbacks.GetProperty("sha256").GetString());
        Assert.Equal(
            "application_callback",
            Assert.Single(callbacks.GetProperty("temporaryApplicationExports").EnumerateArray()).GetString());
        Assert.Equal(
            ["callback_address", "netwasm_calli_ii"],
            callbacks.GetProperty("temporaryRuntimeExports").EnumerateArray().Select(value => value.GetString()));
        // Issue 226: the unmanaged calli trampolines the object defines.
        Assert.Equal(
            "netwasm_calli_ii",
            Assert.Single(callbacks.GetProperty("trampolines").EnumerateArray()).GetString());
        Assert.Equal(
            support.AskingTrampolines,
            callbacks.GetProperty("askingTrampolines").EnumerateArray().Select(value => value.GetString()));
        var callback = Assert.Single(callbacks.GetProperty("callbacks").EnumerateArray());
        Assert.Equal("runtime_callback", callback.GetProperty("runtimeImportSymbol").GetString());
        Assert.Equal(addressName, callback.GetProperty("parameters")[1].GetString());
        Assert.Equal(JsonValueKind.Null, callback.GetProperty("returnType").ValueKind);
    }

    [Fact]
    public void RejectsUninitializedNativeFactsBeforeAnyWrite() =>
        AssertNoWrites<InvalidOperationException>(
            new(CliTestData.Compilation() with { NativeImports = default }, "app.wasm", "app.callbacks.o"),
            "The compiler native import facts are uninitialized.");

    [Fact]
    public void RejectsInvalidCallbackSupportBeforeAnyWrite()
    {
        var support = CliTestData.CallbackSupport(WasmValueType.I32) with { Sha256 = new string('0', 64) };

        AssertNoWrites<InvalidOperationException>(
            new(CliTestData.Compilation(nativeCallbackSupport: support), "app.wasm", "app.callbacks.o")
            {
                RuntimeLayoutPath = "layout.json",
            });
    }

    [Fact]
    public void RejectsCallbacksWithoutARuntimeLayoutBeforeAnyWrite() =>
        AssertNoWrites<CompilerException>(
            new(
                CliTestData.Compilation(nativeCallbackSupport: CliTestData.CallbackSupport(WasmValueType.I32)),
                "app.wasm",
                "app.callbacks.o"),
            "NW1000: native callbacks require -runtimelayout");

    [Theory]
    [InlineData("APP.WASM", null, null)]
    [InlineData(null, "App.Callbacks.O", null)]
    [InlineData(null, null, "layout.json")]
    public void RejectsOutputsThatDifferOnlyByCaseBeforeAnyWrite(
        string? layoutPath, string? metadataPath, string? symbolsPath) =>
        AssertNoWrites<CompilerException>(
            new(CliTestData.Compilation(), "app.wasm", "app.callbacks.o")
            {
                RuntimeLayoutPath = layoutPath ?? "layout.json",
                CompilerMetadataPath = metadataPath,
                MethodSymbolsPath = symbolsPath,
            },
            "NW1000: compiler output and sidecar paths must be distinct");

    [Fact]
    public void RejectsAMissingTypeSymbolsSidecarBeforeAnyWrite() =>
        AssertNoWrites<InvalidOperationException>(
            new(CliTestData.Compilation(), "app.wasm", "app.callbacks.o") { TypeSymbolsPath = "app.wasm.type-symbols" },
            "the compile did not produce its type-symbols sidecar");

    [Fact]
    public void RejectsMissingStackTraceSymbolsBeforeAnyWrite() =>
        AssertNoWrites<InvalidOperationException>(
            new(CliTestData.Compilation(), "app.wasm", "app.callbacks.o") { MethodSymbolsPath = "app.wasm.method-symbols" },
            "stack-trace instrumentation did not produce its method-symbols sidecar");

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => CreateWriter(new RecordingFiles()).Write(null!));
    }

    private static void AssertNoWrites<TException>(CompilerArtifactWriteRequest request, string? message = null)
        where TException : Exception
    {
        var files = new RecordingFiles();

        var exception = Assert.Throws<TException>(() => CreateWriter(files).Write(request));

        if (message is not null)
        {
            Assert.Equal(message, exception.Message);
        }
        Assert.Empty(files.Operations);
    }

    // The writer composed of its real actors, as the command line composes it.
    private static CompilerArtifactWriter CreateWriter(RecordingFiles files)
    {
        var features = new CompilerRuntimeFeatureLister();
        return new(
            new CompilerArtifactValidator(new NativeCallbackSupportArtifactValidator()),
            new CompilerSymbolSidecarSelector(),
            new CompilerRuntimeLayoutBuilder(features),
            new CompilerMetadataSidecarBuilder(features),
            new CompilerCallbackObjectWriter(files, files),
            new LazyPieceWriter(files, files, files),
            new CoreModuleFileWriter(files, files),
            files,
            files);
    }

    private static JsonDocument Json(RecordingFiles files, string path) =>
        JsonDocument.Parse(files.TextWrites.Single(write => write.Path == path).Content);
}
