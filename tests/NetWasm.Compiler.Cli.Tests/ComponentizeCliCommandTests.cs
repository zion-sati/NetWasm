// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ManagedExecutables;

namespace NetWasm.Compiler.Cli.Tests;

public sealed class ComponentizeCliCommandTests
{
    [Theory]
    [InlineData("None", FinalWasmOptimization.None, null, ManagedInliningHints.Auto)]
    [InlineData("O3", FinalWasmOptimization.O3, "IgnoreAggressive", ManagedInliningHints.IgnoreAggressive)]
    [InlineData("Oz", FinalWasmOptimization.Oz, "Preserve", ManagedInliningHints.Preserve)]
    public void PackagesTheComponentAndWritesItsManifest(
        string optimize, FinalWasmOptimization expectedOptimization, string? hints, ManagedInliningHints expectedHints)
    {
        var harness = new Harness("wasm32");
        string[] arguments =
        [
            "-coremodule:app.wasm", "-runtimemodule:runtime.wasm", "-wit:contract.wit", "-out:component.wasm",
            "-manifest:component.json", $"-optimize:{optimize}",
        ];

        var result = harness.Run(hints is null ? arguments : [.. arguments, $"-managedinlininghints:{hints}"]);

        Assert.Equal(0, result);
        Assert.True(harness.Validator.Called);
        var request = harness.Packager.Request!;
        Assert.Equal("app.wasm", request.CoreModulePath);
        Assert.Equal("runtime.wasm", request.RuntimeModulePath);
        Assert.Equal("component.wasm", request.OutputPath);
        Assert.Equal(ComponentTarget.Wasm32Wasi03, request.Target);
        Assert.Equal(expectedOptimization, request.Optimization);
        Assert.Equal(expectedHints, request.OptimizationOverrides?.ManagedInliningHints ?? ManagedInliningHints.Auto);
        Assert.False(request.OptimizationOverrides?.Converge ?? false);
        var manifest = Assert.Single(harness.Files.TextWrites);
        Assert.Equal("component.json", manifest.Path);
        Assert.Contains("\"world\": \"main\"", manifest.Content, StringComparison.Ordinal);
        Assert.DoesNotContain('\r', manifest.Content);
    }

    // A command's component lifts wasi:cli/run as its Main declares; a library has no entry.
    [Fact]
    public void PackagesACommandWithItsEntryAbi()
    {
        var harness = new Harness("wasm32");

        harness.Run(
            "-coremodule:app.wasm", "-wit:contract.wit", "-out:component.wasm", "-manifest:component.json",
            "-entryassembly:App.dll");

        Assert.Equal("App.dll", harness.EntryPoints.Path);
        Assert.Same(RecordingEntryPoints.Abi, harness.Packager.Request!.ManagedExecutableEntryPoint);

        var library = new Harness("wasm32");
        library.Run("-coremodule:app.wasm", "-wit:contract.wit", "-out:component.wasm", "-manifest:component.json");
        Assert.Null(library.EntryPoints.Path);
        Assert.Null(library.Packager.Request!.ManagedExecutableEntryPoint);
    }

    // A plain core module is the linked module itself: it needs no component manifest.
    [Fact]
    public void WritesAPlainCoreModuleWithoutAManifest()
    {
        var harness = new Harness("wasm32");

        var result = harness.Run(
            "-coremodule:app.wasm", "-runtimemodule:runtime.wasm", "-wit:contract.wit", "-out:plugin.wasm",
            "-plaincoremodule");

        Assert.Equal(0, result);
        Assert.True(harness.Validator.Called);
        Assert.True(harness.Packager.Request!.PlainCoreModule);
        Assert.Equal("plugin.wasm", harness.Packager.Request.OutputPath);
        Assert.Empty(harness.Files.TextWrites);
    }

    [Fact]
    public void PackagesAWasm64Component()
    {
        var harness = new Harness("wasm64");

        harness.Run(
            "-coremodule:app.wasm", "-wit:contract.wit", "-out:component.wasm", "-manifest:component.json",
            "-platform:wasm64");

        Assert.Equal(ComponentTarget.Wasm64Wasi03, harness.Packager.Request!.Target);
        Assert.Contains("wasm64", Assert.Single(harness.Files.TextWrites).Content, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Preserve")]
    public void ConvergesTheOptimizerOnlyWhenAsked(string? hints)
    {
        var harness = new Harness("wasm32");
        string[] arguments =
        [
            "-coremodule:app.wasm", "-runtimemodule:runtime.wasm", "-wit:contract.wit", "-out:component.wasm",
            "-manifest:component.json", "-optimize:O3", "-converge",
        ];

        Assert.Equal(0, harness.Run(hints is null ? arguments : [.. arguments, $"-managedinlininghints:{hints}"]));

        var overrides = harness.Packager.Request!.OptimizationOverrides!;
        Assert.True(overrides.Converge);
        Assert.Null(overrides.LowMemoryUnused);
        Assert.Equal(hints is null ? ManagedInliningHints.Auto : ManagedInliningHints.Preserve, overrides.ManagedInliningHints);
    }

    // Without the option the choice is the preset's.
    [Theory]
    [InlineData(null, null)]
    [InlineData("-mergesimilarfunctions", true)]
    [InlineData("-mergesimilarfunctions-", false)]
    public void PassesTheChoiceOfMergingSimilarFunctions(string? option, bool? merge)
    {
        var harness = new Harness("wasm32");
        string[] arguments =
        [
            "-coremodule:app.wasm", "-runtimemodule:runtime.wasm", "-wit:contract.wit", "-out:component.wasm",
            "-manifest:component.json", "-optimize:Oz",
        ];

        Assert.Equal(0, harness.Run(option is null ? arguments : [.. arguments, option]));

        var overrides = harness.Packager.Request!.OptimizationOverrides;
        Assert.Equal(merge, overrides?.MergeSimilarFunctions);
        Assert.NotEqual(true, overrides?.Converge);
    }

    [Fact]
    public void AllowsRelaxedSimdOnlyWhenAsked()
    {
        var harness = new Harness("wasm32");

        Assert.Equal(0, harness.Run(
            "-coremodule:app.wasm", "-runtimemodule:runtime.wasm", "-wit:contract.wit", "-out:component.wasm",
            "-manifest:component.json", "-optimize:Oz", "-relaxedsimd"));

        Assert.True(harness.Packager.Request!.OptimizationOverrides!.RelaxedSimd);
    }

    [Theory]
    [InlineData("-lowmemoryunused-", false)]
    [InlineData("-lowmemoryunused", true)]
    public void PassesAnExplicitLowMemoryChoiceToTheOptimizer(string option, bool expected)
    {
        var harness = new Harness("wasm32");

        Assert.Equal(0, harness.Run(
            "-coremodule:app.wasm", "-runtimemodule:runtime.wasm", "-wit:contract.wit", "-out:component.wasm",
            "-manifest:component.json", "-optimize:O3", option));

        var overrides = harness.Packager.Request!.OptimizationOverrides!;
        Assert.Equal(expected, overrides.LowMemoryUnused);
        Assert.False(overrides.Converge);
    }

    [Fact]
    public void LeavesTheLowMemoryChoiceToThePresetWhenNotAsked()
    {
        var harness = new Harness("wasm32");

        Assert.Equal(0, harness.Run(
            "-coremodule:app.wasm", "-runtimemodule:runtime.wasm", "-wit:contract.wit", "-out:component.wasm",
            "-manifest:component.json", "-optimize:O3"));

        Assert.Null(harness.Packager.Request!.OptimizationOverrides?.LowMemoryUnused);
    }

    [Fact]
    public void RejectsInvalidHintsBeforeReadingTheWitOrPackaging()
    {
        var harness = new Harness("wasm32");

        Assert.Throws<CompilerException>(() => harness.Run(
            "-coremodule:app.wasm", "-wit:contract.wit", "-out:component.wasm", "-manifest:component.json",
            "-managedinlininghints:invalid"));

        Assert.False(harness.Validator.Called);
        Assert.Null(harness.Packager.Request);
        Assert.Empty(harness.Files.TextWrites);
    }

    [Fact]
    public void ReportsTheCommandNameAndOptions()
    {
        var command = new Harness("wasm32").Command;

        Assert.Equal("componentize", command.Name);
        Assert.Same(ComponentizeCliOptions.Names, command.Options);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var documents = new RecordingDocuments();
        var validator = new RecordingValidator();
        var manifests = new RecordingManifestBuilder(null!);
        var packager = new RecordingPackager();
        var inputs = new RecordingManifestInputs();
        var files = new RecordingFiles();
        var hints = new ManagedInliningHintsParser();

        var entries = new RecordingEntryPoints();

        Assert.Throws<ArgumentNullException>(() =>
            new ComponentizeCliCommand(null!, validator, manifests, packager, inputs, files, hints, entries, new WitWorldSelector(new WitWorldSpecifierFormatter())));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentizeCliCommand(documents, null!, manifests, packager, inputs, files, hints, entries, new WitWorldSelector(new WitWorldSpecifierFormatter())));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentizeCliCommand(documents, validator, null!, packager, inputs, files, hints, entries, new WitWorldSelector(new WitWorldSpecifierFormatter())));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentizeCliCommand(documents, validator, manifests, null!, inputs, files, hints, entries, new WitWorldSelector(new WitWorldSpecifierFormatter())));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentizeCliCommand(documents, validator, manifests, packager, null!, files, hints, entries, new WitWorldSelector(new WitWorldSpecifierFormatter())));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentizeCliCommand(documents, validator, manifests, packager, inputs, null!, hints, entries, new WitWorldSelector(new WitWorldSpecifierFormatter())));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentizeCliCommand(documents, validator, manifests, packager, inputs, files, null!, entries, new WitWorldSelector(new WitWorldSpecifierFormatter())));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentizeCliCommand(documents, validator, manifests, packager, inputs, files, hints, null!, new WitWorldSelector(new WitWorldSpecifierFormatter())));
        Assert.Throws<ArgumentNullException>(() =>
            new ComponentizeCliCommand(documents, validator, manifests, packager, inputs, files, hints, entries, null!));
    }

    private sealed class Harness
    {
        public Harness(string target)
        {
            Command = new ComponentizeCliCommand(
                new RecordingDocuments(),
                Validator,
                new RecordingManifestBuilder(new ComponentManifest(
                    1, "example:test@1.0.0", "main", target, "0.3", "utf8", "hash", "wasm-tools 1", [], [], [], [])),
                Packager,
                new RecordingManifestInputs(),
                Files,
                new ManagedInliningHintsParser(),
                EntryPoints, new WitWorldSelector(new WitWorldSpecifierFormatter()));
        }

        public RecordingEntryPoints EntryPoints { get; } = new();

        public RecordingValidator Validator { get; } = new();
        public RecordingPackager Packager { get; } = new();
        public RecordingFiles Files { get; } = new();
        public ComponentizeCliCommand Command { get; }

        public int Run(params string[] arguments) =>
            Command.Run(NwcTestArguments.Read(ComponentizeCliOptions.Names, arguments));
    }

    private sealed class RecordingDocuments : IWitDocumentReader
    {
        public WitDocument Read(string path) =>
            new([], [], [new WitWorld(0, "main", "example:test@1.0.0", [], [])], [], "{}");
    }

    private sealed class RecordingValidator : IWitWorldValidator
    {
        public bool Called { get; private set; }

        public void Validate(WitDocument document, WitWorld world) => Called = true;
    }

    private sealed class RecordingManifestBuilder(ComponentManifest manifest) : IComponentManifestBuilder
    {
        public ComponentManifest Build(
            WitDocument document, WitWorld world, ComponentTarget target, ComponentManifestInputs inputs) => manifest;
    }

    private sealed class RecordingEntryPoints : IManagedEntryPointReader
    {
        public static ManagedExecutableEntryPointAbi Abi { get; } = new(
            ManagedExecutableParameterShape.StringArray,
            ManagedExecutableReturnShape.ExitCode,
            ManagedExecutableCompletionShape.Asynchronous);

        public string? Path { get; private set; }

        public ManagedEntryPoint Read(string assemblyPath)
        {
            Path = assemblyPath;
            return new("Program", "Main", 0x06000001, Abi);
        }
    }

    private sealed class RecordingPackager : IComponentPackager
    {
        public ComponentPackageRequest? Request { get; private set; }

        public void Package(ComponentPackageRequest request) => Request = request;
    }

    private sealed class RecordingManifestInputs : IComponentManifestInputReader
    {
        public ComponentManifestInputs Read(ComponentizeCliOptions options) =>
            new(ComponentJavaScriptBoundary.Empty, ComponentAdapterVersions.None);
    }
}
