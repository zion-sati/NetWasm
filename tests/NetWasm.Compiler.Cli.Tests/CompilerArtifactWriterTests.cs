// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Cli.Tests;

// The order of the writes and what flows into them, over fakes of every actor the writer composes.
public sealed class CompilerArtifactWriterTests
{
    private readonly RecordingFiles _files = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => Writer().Write(null!));
        Assert.Throws<ArgumentNullException>(() => new CompilerArtifactWriter(null!, Symbols(), Layouts(), Metadata(), Callbacks(), Pieces(), Modules(), _files, _files));
        Assert.Throws<ArgumentNullException>(() => new CompilerArtifactWriter(Validator(), null!, Layouts(), Metadata(), Callbacks(), Pieces(), Modules(), _files, _files));
        Assert.Throws<ArgumentNullException>(() => new CompilerArtifactWriter(Validator(), Symbols(), null!, Metadata(), Callbacks(), Pieces(), Modules(), _files, _files));
        Assert.Throws<ArgumentNullException>(() => new CompilerArtifactWriter(Validator(), Symbols(), Layouts(), null!, Callbacks(), Pieces(), Modules(), _files, _files));
        Assert.Throws<ArgumentNullException>(() => new CompilerArtifactWriter(Validator(), Symbols(), Layouts(), Metadata(), null!, Pieces(), Modules(), _files, _files));
        Assert.Throws<ArgumentNullException>(() => new CompilerArtifactWriter(Validator(), Symbols(), Layouts(), Metadata(), Callbacks(), null!, Modules(), _files, _files));
        Assert.Throws<ArgumentNullException>("coreModules", () => new CompilerArtifactWriter(Validator(), Symbols(), Layouts(), Metadata(), Callbacks(), Pieces(), null!, _files, _files));
        Assert.Throws<ArgumentNullException>(() => new CompilerArtifactWriter(Validator(), Symbols(), Layouts(), Metadata(), Callbacks(), Pieces(), Modules(), null!, _files));
        Assert.Throws<ArgumentNullException>(() => new CompilerArtifactWriter(Validator(), Symbols(), Layouts(), Metadata(), Callbacks(), Pieces(), Modules(), _files, null!));
    }

    [Fact]
    public void EveryRequestedSidecarIsWrittenInOrderAndTheCoreModuleLast()
    {
        var compilation = CliTestData.Compilation() with { Pieces = [new("editor", 0, [4], 1)] };
        var request = new CompilerArtifactWriteRequest(compilation, "out/app.wasm", "out/app.callbacks.o")
        {
            RuntimeLayoutPath = "layout.json",
            InteropManifestPath = "interop.json",
            CompilerMetadataPath = "metadata.json",
            TypeSymbolsPath = "type-symbols",
            MethodSymbolsPath = "method-symbols",
        };

        var artifact = new SymbolSidecarArtifact(SymbolSidecarKind.Type, [1]);

        Writer(selected: new(new("type-symbols", artifact), new("method-symbols", artifact))).Write(request);

        Assert.Equal(
            [
                "validate", "select", "layout", "callback:out/app.callbacks.o", "text:layout.json", "text:interop.json",
                "binary:type-symbols", "metadata", "text:metadata.json", "binary:method-symbols", "pieces:out/app.wasm:1",
                "module:out/app.wasm",
            ],
            _files.Operations);
    }

    [Fact]
    public void TheSymbolsSidecarsAreWrittenAtTheSelectedPaths()
    {
        var type = new CompilerSymbolSidecar("chosen-type", new SymbolSidecarArtifact(SymbolSidecarKind.Type, [1, 2]));
        var method = new CompilerSymbolSidecar("chosen-method", new SymbolSidecarArtifact(SymbolSidecarKind.Method, [3]));

        Writer(selected: new(type, method)).Write(new(CliTestData.Compilation(), "app.wasm", "app.callbacks.o"));

        Assert.Equal(["chosen-type", "chosen-method"], _files.BinaryWrites.Select(write => write.Path));
        Assert.Equal([[1, 2], [3]], _files.BinaryWrites.Select(write => write.Content));
    }

    [Fact]
    public void WithNoSidecarPathsOnlyTheCallbackObjectAndThePiecesAreHandledBeforeTheModule()
    {
        Writer().Write(new(CliTestData.Compilation(), "app.wasm", "app.callbacks.o"));

        Assert.Equal(
            ["validate", "select", "layout", "callback:app.callbacks.o", "metadata", "pieces:app.wasm:0", "module:app.wasm"],
            _files.Operations);
    }

    [Fact]
    public void TheBuiltLayoutAndMetadataAndTheManifestAreWhatTheSidecarsHold()
    {
        var compilation = CliTestData.Compilation("wasm64");

        Writer().Write(new(compilation, "app.wasm", "app.callbacks.o")
        {
            RuntimeLayoutPath = "layout.json",
            InteropManifestPath = "interop.json",
            CompilerMetadataPath = "metadata.json",
        });

        using var layout = Json("layout.json");
        Assert.Equal(7, layout.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("fake-layout", layout.RootElement.GetProperty("target").GetString());
        using var interop = Json("interop.json");
        Assert.Equal("wasm64", interop.RootElement.GetProperty("target").GetString());
        using var metadata = Json("metadata.json");
        Assert.Equal(9, metadata.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("fake-metadata", metadata.RootElement.GetProperty("target").GetString());
    }

    [Fact]
    public void TheRequestAndTheCompilationFlowToEachActor()
    {
        var support = CliTestData.CallbackSupport(WasmValueType.I32);
        var compilation = CliTestData.Compilation(nativeCallbackSupport: support);
        var request = new CompilerArtifactWriteRequest(compilation, "out/app.wasm", "out/app.callbacks.o") { RuntimeLayoutPath = "layout.json" };
        var validator = Validator();
        var symbols = Symbols();
        var layouts = Layouts();
        var metadata = Metadata();
        var callbacks = Callbacks();
        var pieces = Pieces();

        new CompilerArtifactWriter(validator, symbols, layouts, metadata, callbacks, pieces, Modules(), _files, _files).Write(request);

        Assert.Same(request, validator.Seen);
        Assert.Same(request, symbols.Seen);
        Assert.Same(compilation, layouts.SeenCompilation);
        Assert.Equal("out/app.callbacks.o", layouts.SeenCallbackObjectPath);
        Assert.Same(compilation, metadata.Seen);
        Assert.Same(support, callbacks.SeenSupport);
        Assert.Equal("out/app.wasm", pieces.SeenCoreModulePath);
    }

    [Fact]
    public void AFailedCheckWritesNothingAndAsksNothingElse()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Writer(failValidation: true).Write(new(CliTestData.Compilation(), "app.wasm", "app.callbacks.o")));

        Assert.Equal(["validate"], _files.Operations);
    }

    private CompilerArtifactWriter Writer(CompilerSymbolSidecars? selected = null, bool failValidation = false) =>
        new(Validator(failValidation), Symbols(selected), Layouts(), Metadata(), Callbacks(), Pieces(), Modules(), _files, _files);

    private JsonDocument Json(string path) => JsonDocument.Parse(_files.TextWrites.Single(write => write.Path == path).Content);

    private Validation Validator(bool fail = false) => new(_files.Operations, fail);

    private Selection Symbols(CompilerSymbolSidecars? selected = null) => new(_files.Operations, selected ?? new(null, null));

    private LayoutBuild Layouts() => new(_files.Operations);

    private MetadataBuild Metadata() => new(_files.Operations);

    private CallbackWrites Callbacks() => new(_files.Operations);

    private PieceWrites Pieces() => new(_files.Operations);

    private ModuleWrites Modules() => new(_files.Operations);

    private sealed class ModuleWrites(List<string> operations) : ICoreModuleFileWriter
    {
        public void Write(string coreModulePath, ManagedModuleCompilation compilation) => operations.Add($"module:{coreModulePath}");
    }

    private sealed class Validation(List<string> operations, bool fail) : ICompilerArtifactValidator
    {
        public CompilerArtifactWriteRequest? Seen { get; private set; }

        public void Validate(CompilerArtifactWriteRequest request)
        {
            operations.Add("validate");
            Seen = request;
            if (fail) throw new InvalidOperationException("invalid");
        }
    }

    private sealed class Selection(List<string> operations, CompilerSymbolSidecars selected) : ICompilerSymbolSidecarSelector
    {
        public CompilerArtifactWriteRequest? Seen { get; private set; }

        public CompilerSymbolSidecars Select(CompilerArtifactWriteRequest request)
        {
            operations.Add("select");
            Seen = request;
            return selected;
        }
    }

    private sealed class LayoutBuild(List<string> operations) : ICompilerRuntimeLayoutBuilder
    {
        public ManagedModuleCompilation? SeenCompilation { get; private set; }

        public string? SeenCallbackObjectPath { get; private set; }

        public CompilerRuntimeLayout Build(ManagedModuleCompilation compilation, string callbackObjectPath)
        {
            operations.Add("layout");
            SeenCompilation = compilation;
            SeenCallbackObjectPath = callbackObjectPath;
            return new(7, "fake-layout", 0, null, [], [], []);
        }
    }

    private sealed class MetadataBuild(List<string> operations) : ICompilerMetadataSidecarBuilder
    {
        public ManagedModuleCompilation? Seen { get; private set; }

        public CompilerMetadataSidecar Build(ManagedModuleCompilation compilation)
        {
            operations.Add("metadata");
            Seen = compilation;
            return new(9, "fake-metadata", [], []);
        }
    }

    private sealed class CallbackWrites(List<string> operations) : ICompilerCallbackObjectWriter
    {
        public WasmNativeCallbackSupportArtifact? SeenSupport { get; private set; }

        public void Write(string path, WasmNativeCallbackSupportArtifact? support)
        {
            operations.Add("callback:" + path);
            SeenSupport = support;
        }
    }

    private sealed class PieceWrites(List<string> operations) : ILazyPieceWriter
    {
        public string? SeenCoreModulePath { get; private set; }

        public void Write(string coreModulePath, ImmutableArray<CodeSplittingPiece> pieces)
        {
            operations.Add($"pieces:{coreModulePath}:{(pieces.IsDefault ? 0 : pieces.Length)}");
            SeenCoreModulePath = coreModulePath;
        }
    }
}
