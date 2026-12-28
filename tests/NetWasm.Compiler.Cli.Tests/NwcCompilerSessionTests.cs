// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Cli.Tests;

public sealed class NwcCompilerSessionTests
{
    private static readonly EntityKey Main = new(new AssemblyIdentity("App"), 0x06000001);

    [Theory]
    [InlineData(WasmTarget.Wasm32, "wasm32")]
    [InlineData(WasmTarget.Wasm64, "wasm64")]
    public void MapsEveryCompilerFact(WasmTarget target, string expectedTarget)
    {
        var symbols = new SymbolSidecarArtifact(SymbolSidecarKind.Method, [41, 42]);
        var types = new SymbolSidecarArtifact(SymbolSidecarKind.Type, [1]);
        var callbacks = CliTestData.CallbackSupport(WasmValueType.I32);
        var result = new ModuleCompilationResult([0, 97, 115, 109], CliTestData.InteropManifest(expectedTarget), 99)
        {
            MethodSymbols = symbols,
            TypeSymbols = types,
            RuntimeFeatures = [NetWasmRuntimeFeatureIds.LocalTime],
            FunctionImports = [new("host", "read", WasmFunctionType.Create(CliValueKind.I4))],
            NativeImports = [new("library", "compute", [WasmValueType.F64], WasmValueType.I64)],
            NativeCallbackSupport = callbacks,
            Patch = [5],
            LoadPatch = new("b1", [6]),
            RestartReason = "gone",
            HotReloadBuild = new("App", "b2", "b1"),
        };
        var compiler = new RecordingCompiler(result);
        var options = Options(target);

        var actual = new NwcCompilerSession(compiler, new Disposable()).Compile(options);

        Assert.Same(options, compiler.Options);
        Assert.Same(result.ApplicationModule, actual.CoreModule);
        Assert.Equal(99, actual.StaticDataEnd);
        Assert.Same(result.InteropManifest, actual.InteropManifest);
        Assert.Same(symbols, actual.MethodSymbols);
        Assert.Same(types, actual.TypeSymbols);
        Assert.Equal(expectedTarget, actual.Target);
        Assert.Equal(result.RuntimeFeatures, actual.RuntimeFeatures);
        Assert.Equal(result.FunctionImports, actual.FunctionImports);
        Assert.Equal(result.NativeImports, actual.NativeImports);
        Assert.Same(callbacks, actual.NativeCallbackSupport);
        Assert.Same(result.Patch, actual.Patch);
        Assert.Same(result.LoadPatch, actual.LoadPatch);
        Assert.Equal("gone", actual.RestartReason);
        Assert.Same(result.HotReloadBuild, actual.HotReloadBuild);
        Assert.Null(actual.EntryPoint);
        Assert.True(actual.SynchronousEntry);
    }

    [Fact]
    public void LeavesTheSidecarsOutWhenTheCompileHasNone()
    {
        var result = new ModuleCompilationResult([], CliTestData.InteropManifest("wasm32"), 0);

        var actual = new NwcCompilerSession(new RecordingCompiler(result), new Disposable())
            .Compile(Options(WasmTarget.Wasm32));

        Assert.Null(actual.TypeSymbols);
        Assert.Null(actual.MethodSymbols);
    }

    // An entry export completes before it returns unless Main is asynchronous: an
    // asynchronous Main is a callback-lifted wasi:cli/run, however CoreLib enters it.
    [Theory]
    [InlineData(false, false, false, true)]
    [InlineData(true, false, false, true)]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, false, false)]
    public void RecordsWhetherTheEntryExportCompletesSynchronously(
        bool hasEntry, bool isAsync, bool enteredThroughCoreLib, bool expected)
    {
        var program = new ReachableProgram(
            hasEntry ? new MethodDefinitionModel(Main, Main, "Main", true, null!, 0) : null,
            ProgramCollections.EmptyDictionary<EntityKey, ManagedMethodBody>(),
            [], [], [], [], [], [],
            ImmutableDictionary<EntityKey, MethodRootMap>.Empty,
            ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty,
            [])
        {
            JavaScriptAsyncBindings = isAsync
                ? ImmutableDictionary<EntityKey, JavaScriptAsyncMethodBinding>.Empty.Add(
                    Main,
                    new JavaScriptAsyncMethodBinding(Main, default, null!, null!, null!, null!)
                    {
                        CommandEntry = enteredThroughCoreLib
                            ? new(new MethodInstanceModel(null!, null!, [], null!), null!, null!)
                            : null,
                    })
                : ImmutableDictionary<EntityKey, JavaScriptAsyncMethodBinding>.Empty,
        };
        var result = ModuleCompilationResult.Of(
            new CompilationResult([], program, null!, CliTestData.InteropManifest("wasm32"), 0));

        var actual = new NwcCompilerSession(new RecordingCompiler(result), new Disposable())
            .Compile(Options(WasmTarget.Wasm32));

        Assert.Equal(expected, actual.SynchronousEntry);
    }

    [Fact]
    public void DisposesTheServicesItOwns()
    {
        var services = new Disposable();
        var session = new NwcCompilerSession(new RecordingCompiler(null!), services);

        session.Dispose();

        Assert.True(services.Disposed);
    }

    [Fact]
    public void ComposesTheCompilerWithTheWasmToolsTheOptionsName()
    {
        var factory = new NwcCompilerSessionFactory(new RecordingConsole());

        using var standard = factory.Create(null);
        using var selected = factory.Create(new ExternalToolCommand("node", ["run.mjs", "wasm-tools.wasm"]));

        Assert.IsType<NwcCompilerSession>(standard);
        Assert.IsType<NwcCompilerSession>(selected);
    }

    // The loaded compiler's: it leaves a full compile, and so a program nothing is kept of, to the nwc that asked.
    [Fact]
    public void TheCompilerOfServedEditsStopsWhereAFullCompileWouldStart()
    {
        using var assets = TestAssets.Create();
        var guard = new ProjectFilesGuard(new IdleCondition(TimeSpan.MaxValue, TimeProvider.System));
        var compile = new ServedCompile(null, new(), new());
        using var session = new ServedCompilerSessionFactory(new RecordingConsole(), guard, compile).Create(null);

        Assert.Throws<FullCompileNeededException>(() => session.Compile(
            new CompilerOptions(assets.Application, [assets.Library, assets.CoreLib], "NetWasm.Fixtures.Application.EntryPoint", "Run", [], WasmTarget.Wasm32)));

        Assert.Throws<ArgumentNullException>("console", () => new ServedCompilerSessionFactory(null!, guard, compile));
        Assert.Throws<ArgumentNullException>("guard", () => new ServedCompilerSessionFactory(new RecordingConsole(), null!, compile));
        Assert.Throws<ArgumentNullException>("compile", () => new ServedCompilerSessionFactory(new RecordingConsole(), guard, null!));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var compiler = new RecordingCompiler(null!);

        Assert.Throws<ArgumentNullException>(() => new NwcCompilerSession(null!, new Disposable()));
        Assert.Throws<ArgumentNullException>(() => new NwcCompilerSession(compiler, null!));
        Assert.Throws<ArgumentNullException>(() =>
            new NwcCompilerSession(compiler, new Disposable()).Compile(null!));
        Assert.Throws<ArgumentNullException>(() => new NwcCompilerSessionFactory(null!));
        Assert.Null(compiler.Options);
    }

    private static CompilerOptions Options(WasmTarget target) => new("App.dll", [], "Entry", "Run", [], target);

    private sealed class RecordingCompiler(ModuleCompilationResult result) : INetWasmModuleCompiler
    {
        public CompilerOptions? Options { get; private set; }

        public ModuleCompilationResult Compile(CompilerOptions options)
        {
            Options = options;
            return result;
        }
    }

    private sealed class Disposable : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }
}
