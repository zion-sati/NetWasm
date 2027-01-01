// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Diagnostics;

namespace NetWasm.Compiler.Cli.Tests;

public sealed class CompileCliCommandTests
{
    private static readonly ManagedExecutableEntryPointAbi AsyncMain = new(
        ManagedExecutableParameterShape.None,
        ManagedExecutableReturnShape.ExitCode,
        ManagedExecutableCompletionShape.Asynchronous);

    [Fact]
    public void CompilesAnExecutableFromTheAssemblyEntryPoint()
    {
        var abi = new ManagedExecutableEntryPointAbi(
            ManagedExecutableParameterShape.StringArray, ManagedExecutableReturnShape.Void);
        var harness = new Harness(new ManagedEntryPoint("Example.Program", "Main", 0x06000007, abi));

        var result = harness.Run("App.dll", "-out:bin/app.wasm");

        Assert.Equal(0, result);
        Assert.Equal(["App.dll"], harness.EntryPoints.Reads);
        var options = harness.Sessions.Options!;
        Assert.Equal("App.dll", options.EntryAssemblyPath);
        Assert.Equal("Example.Program", options.EntryTypeName);
        Assert.Equal("Main", options.EntryMethodName);
        Assert.Equal(0x06000007, options.EntryMethodToken);
        Assert.Equal(CompilerEntryPointKind.ManagedExecutable, options.EntryPointKind);
        Assert.True(harness.Sessions.Disposed);
        var request = harness.Artifacts.Request!;
        Assert.Equal("bin/app.wasm", request.CoreModulePath);
        Assert.Equal("bin/app.callbacks.o", request.CallbackObjectPath);
        Assert.Equal(abi, request.Compilation.EntryPoint);
        Assert.Null(request.RuntimeLayoutPath);
        Assert.Null(request.InteropManifestPath);
        Assert.Null(request.CompilerMetadataPath);
        Assert.Null(request.TypeSymbolsPath);
        Assert.Null(request.MethodSymbolsPath);
    }

    [Theory]
    [InlineData(true, ManagedExecutableCompletionShape.Synchronous)]
    [InlineData(false, ManagedExecutableCompletionShape.Asynchronous)]
    public void RecordsHowTheCompiledEntryOfAnAsyncMainCompletes(
        bool synchronousEntry, ManagedExecutableCompletionShape expected)
    {
        var harness = new Harness(
            new ManagedEntryPoint("Example.Program", "Main", 1, AsyncMain),
            CliTestData.Compilation() with { SynchronousEntry = synchronousEntry });

        harness.Run("App.dll", "-out:app.wasm");

        Assert.Equal(AsyncMain with { CompletionShape = expected }, harness.Artifacts.Request!.Compilation.EntryPoint);
    }

    [Fact]
    public void CompilesAFunctionModuleFromItsEntryMethod()
    {
        var harness = new Harness(entryPoint: null);

        harness.Run("App.dll", "-out:app.wasm", "-target:function", "-entry:Example.Entry::Run");

        Assert.Empty(harness.EntryPoints.Reads);
        var options = harness.Sessions.Options!;
        Assert.Equal("Example.Entry", options.EntryTypeName);
        Assert.Equal("Run", options.EntryMethodName);
        Assert.Null(options.EntryMethodToken);
        Assert.Equal(CompilerEntryPointKind.RawFunction, options.EntryPointKind);
        Assert.Null(harness.Artifacts.Request!.Compilation.EntryPoint);
    }

    [Fact]
    public void CompilesALibraryWithoutAnEntry()
    {
        var harness = new Harness(entryPoint: null);

        harness.Run("Worker.dll", "-out:worker.wasm", "-target:library");

        Assert.Empty(harness.EntryPoints.Reads);
        var options = harness.Sessions.Options!;
        Assert.Equal(CompilerEntryPointKind.Library, options.EntryPointKind);
        Assert.Empty(options.EntryTypeName);
        Assert.Empty(options.EntryMethodName);
    }

    // -linkednativeonly+ binds P/Invokes only into the named native libraries the build links.
    [Fact]
    public void PassesTheLinkedNativeLibrariesOnlyWhenTheBuildLinksThemAll()
    {
        var linked = new Harness(entryPoint: null);
        linked.Run("App.dll", "-out:app.wasm", "-target:library", "-nativelibrary:libfoo", "-linkednativeonly+");
        var unlinked = new Harness(entryPoint: null);
        unlinked.Run("App.dll", "-out:app.wasm", "-target:library", "-nativelibrary:libfoo");

        Assert.Equal(["libfoo"], linked.Sessions.Options!.LinkedNativeLibraries!);
        Assert.Null(unlinked.Sessions.Options!.LinkedNativeLibraries);
    }

    // -missingapierror+ makes a reached method naming a member its type lacks fail the compile.
    [Fact]
    public void PassesTheMissingApiErrorChoice()
    {
        var error = new Harness(entryPoint: null);
        error.Run("App.dll", "-out:app.wasm", "-target:library", "-missingapierror+");
        var warning = new Harness(entryPoint: null);
        warning.Run("App.dll", "-out:app.wasm", "-target:library");

        Assert.True(error.Sessions.Options!.MissingApiAsError);
        Assert.False(warning.Sessions.Options!.MissingApiAsError);
    }

    // -relaxedsimd+ is an opt-in beside whatever managed overrides the command line has.
    [Fact]
    public void PassesTheRelaxedSimdChoice()
    {
        var relaxed = new Harness(entryPoint: null);
        relaxed.Run("App.dll", "-out:app.wasm", "-target:library", "-relaxedsimd+", "-managedmethodinlining:Disabled");
        var alone = new Harness(entryPoint: null);
        alone.Run("App.dll", "-out:app.wasm", "-target:library", "-relaxedsimd+");
        var plain = new Harness(entryPoint: null);
        plain.Run("App.dll", "-out:app.wasm", "-target:library");

        Assert.True(relaxed.Sessions.Options!.OptimizationOverrides!.RelaxedSimd);
        Assert.Equal(ManagedMethodInlining.Disabled, relaxed.Sessions.Options.OptimizationOverrides.ManagedMethodInlining);
        Assert.True(alone.Sessions.Options!.OptimizationOverrides!.RelaxedSimd);
        Assert.False(plain.Sessions.Options!.OptimizationOverrides?.RelaxedSimd ?? false);
    }

    // -javascriptinteroperror+ makes JavaScript interop a program without a JavaScript host reaches fail the compile.
    [Fact]
    public void PassesTheJavaScriptInteropErrorChoice()
    {
        var error = new Harness(entryPoint: null);
        error.Run("App.dll", "-out:app.wasm", "-target:library", "-javascriptinteroperror+");
        var warning = new Harness(entryPoint: null);
        warning.Run("App.dll", "-out:app.wasm", "-target:library");

        Assert.True(error.Sessions.Options!.JavaScriptInteropAsError);
        Assert.False(warning.Sessions.Options!.JavaScriptInteropAsError);
    }

    [Fact]
    public void PassesEveryOptionToTheCompilerAndTheArtifactWriter()
    {
        var harness = new Harness(entryPoint: null);

        harness.Run(
            "App.dll", "-out:app.wasm", "-target:function", "-entry:Example.Entry::Run", "-r:CoreLib.dll",
            "-metadatareference:view.dll", "-originalcontract:contract.dll",
            "-referenceorigin:view.dll;package=Framework.Backport;version=4.5.5;original=contract.dll",
            "-export:add=Example.Math::Add", "-platform:wasm64", "-optimize:O3", "-pathmap:/src=/_/",
            "-source:Entry.cs", "-interopmanifest:interop.json", "-runtimelayout:layout.json",
            "-compilermetadata:metadata.json", "-typesymbols:app.wasm.type-symbols", "-typenames:Full", "-gc:NetWasmGen",
            "-methodsymbols:app.wasm.method-symbols", "-callbackobject:native/callbacks.o", "-wit:contract.wit",
            "-world:example:test/test", "-importmodule:host_ui", "-diagnostictrace:trace.json",
            "-diagnosticlog:compiler.jsonl", "-diagnosticloglevel:Trace", "-jsexportboundary+", "-hostfilesatonce+", "-hosttakesoutput+", "-hostgivessymbols+",
            "-structureddiagnostics+", "-verifycompiledunits+",
            "-projectdirectory:/project", "-intermediatedirectory:/project/obj", "-wasmtoolsnode:node",
            "-wasmtoolscommand:run.mjs", "-wasmtoolsmodule:wasm-tools.wasm",
            "-managedloopinvariantfieldhoisting:Disabled", "-managedstaticdataviewelimination:Enabled",
            "-managedaddresstakenvaluepromotion:Disabled", "-managedmethodinlining:Disabled",
            "-managedbranchprefixduplication:Disabled", "-managedscalarcallpreservation:Enabled",
            "-managedarrayboundscheckelimination:Disabled", "-managedloopunrolling:Enabled",
            "-managedconstantargumentpropagation:Enabled", "-managedstaticarraypopulationelimination:Disabled",
            "-managedconstantcallfolding:Disabled", "-managedswitchbittests:Enabled",
            "-managedknownargumentspecialization:Disabled", "-manageddeadloopdeletion:Disabled",
            "-managedtailrecursionelimination:Disabled", "-manageddeadvalueelimination:Disabled",
            "-managedstaticpreinitialization:Disabled", "-managedconstantmathfolding:Disabled",
            "-startupsnapshot:Disabled",
            "-managedconditionalloopvectorization:Disabled",
            "-manageduntakenbranchelimination:Disabled",
            "-managedcheckedmode:Proofs",
            "-manageddevirtualization:Disabled", "-managedallocationelimination:Enabled",
            "-managedlooprotation:Enabled", "-managedarraystorecheckelimination:Disabled",
            "-manageddispatcherelimination:Disabled",
            "-managedemptyfinallyremoval:Enabled",
            "-managedstructscalarreplacement:Disabled",
            "-managedallocationscalarreplacement:Enabled",
            "-managedidempotentloopcollapse:Disabled",
            "-managedloopstoreforwarding:Enabled",
            "-managedarrayloopidioms:Disabled",
            "-managedloopvectorization:Disabled",
            "-managedpurecallreuse:Disabled",
            "-managedfieldloadreuse:Disabled",
            "-managedconditionalstoremerging:Disabled",
            "-managedinlinearraydata:Disabled",
            "-managedquotientreuse:Disabled",
            "-managedintegercheckelimination:Disabled",
            "-managedloopinvariantexpressionhoisting:Disabled",
            "-managedmulticastinlinedispatch:Enabled",
            "-managednewobjectnullcheckelimination:Disabled",
            "-managedloopstrengthreduction:Disabled",
            "-managedrangebranchfolding:Enabled",
            "-managedunwrittenstaticfieldfolding:Disabled");

        Assert.Equal("node", harness.Sessions.WasmTools!.Executable);
        var options = harness.Sessions.Options!;
        Assert.Equal(["CoreLib.dll"], options.ReferencePaths);
        Assert.Equal(["view.dll"], options.MetadataReferencePaths);
        Assert.Equal(["contract.dll"], options.OriginalContractReferencePaths);
        Assert.Equal(
            new CompilationReferenceOrigin("view.dll", CompilationReferenceRole.Metadata, "Framework.Backport", "4.5.5",
                OriginalReferencePath: "contract.dll"),
            Assert.Single(options.ReferenceOrigins));
        Assert.Equal(new RequestedExport("add", "Example.Math", "Add"), Assert.Single(options.Exports));
        Assert.Equal(WasmTarget.Wasm64, options.Target);
        Assert.Equal(FinalWasmOptimization.O3, options.Optimization);
        Assert.Equal("/src=/_/", options.PathMap);
        Assert.Equal(["Entry.cs"], options.SourcePaths);
        Assert.True(options.EmitStackTrace);
        Assert.True(options.EmitTypeNames);
        Assert.Same(RuntimeCollector.NetWasmGen, options.Collector);
        Assert.Equal("contract.wit", options.WitPath);
        Assert.Equal("example:test/test", options.WitWorld);
        Assert.Equal(["host_ui"], options.ImportModules);
        Assert.Equal("trace.json", options.DiagnosticTracePath);
        Assert.Equal("compiler.jsonl", options.DiagnosticLogPath);
        Assert.Equal(NetWasm.Extensions.Logging.LogLevel.Trace, options.DiagnosticLogLevel);
        Assert.True(options.UseJavaScriptExportBoundary);
        Assert.True(options.HostFilesAnswerAtOnce);
        Assert.True(options.HostTakesOutput);
        Assert.True(options.HostGivesSymbols);
        Assert.True(options.StructuredDiagnostics);
        Assert.True(options.CompiledUnits);
        Assert.True(options.VerifyCompiledUnits);
        Assert.Equal("/project", options.ProjectDirectory);
        Assert.Equal("/project/obj", options.IntermediateOutputPath);
        var overrides = options.OptimizationOverrides!;
        Assert.Equal(ManagedLoopInvariantFieldHoisting.Disabled, overrides.LoopInvariantFieldHoisting);
        Assert.Equal(ManagedStaticDataViewElimination.Enabled, overrides.StaticDataViewElimination);
        Assert.Equal(ManagedBranchPrefixDuplication.Disabled, overrides.BranchPrefixDuplication);
        Assert.Equal(ManagedScalarCallPreservation.Enabled, overrides.ScalarCallPreservation);
        Assert.Equal(ManagedArrayBoundsCheckElimination.Disabled, overrides.ArrayBoundsCheckElimination);
        Assert.Equal(ManagedLoopUnrolling.Enabled, overrides.LoopUnrolling);
        Assert.Equal(ManagedConstantArgumentPropagation.Enabled, overrides.ConstantArgumentPropagation);
        Assert.Equal(ManagedStaticArrayPopulationElimination.Disabled, overrides.StaticArrayPopulationElimination);
        Assert.Equal(ManagedConstantCallFolding.Disabled, overrides.ConstantCallFolding);
        Assert.Equal(ManagedSwitchBitTests.Enabled, overrides.SwitchBitTests);
        Assert.Equal(ManagedKnownArgumentSpecialization.Disabled, overrides.KnownArgumentSpecialization);
        Assert.Equal(ManagedDeadLoopDeletion.Disabled, overrides.DeadLoopDeletion);
        Assert.Equal(ManagedTailRecursionElimination.Disabled, overrides.TailRecursionElimination);
        Assert.Equal(ManagedDeadValueElimination.Disabled, overrides.DeadValueElimination);
        Assert.Equal(ManagedStaticPreinitialization.Disabled, overrides.StaticPreinitialization);
        Assert.Equal(ManagedConstantMathFolding.Disabled, overrides.ConstantMathFolding);
        Assert.Equal(ManagedStartupSnapshot.Disabled, overrides.StartupSnapshot);
        Assert.Equal(ManagedConditionalLoopVectorization.Disabled, overrides.ConditionalLoopVectorization);
        Assert.Equal(ManagedUntakenBranchElimination.Disabled, overrides.UntakenBranchElimination);
        Assert.Equal(ManagedCheckedMode.Proofs, overrides.CheckedMode);
        Assert.Equal(ManagedDevirtualization.Disabled, overrides.Devirtualization);
        Assert.Equal(ManagedAllocationElimination.Enabled, overrides.AllocationElimination);
        Assert.Equal(ManagedLoopRotation.Enabled, overrides.LoopRotation);
        Assert.Equal(ManagedArrayStoreCheckElimination.Disabled, overrides.ArrayStoreCheckElimination);
        Assert.Equal(ManagedDispatcherElimination.Disabled, overrides.DispatcherElimination);
        Assert.Equal(ManagedEmptyFinallyRemoval.Enabled, overrides.EmptyFinallyRemoval);
        Assert.Equal(ManagedStructScalarReplacement.Disabled, overrides.StructScalarReplacement);
        Assert.Equal(ManagedAllocationScalarReplacement.Enabled, overrides.AllocationScalarReplacement);
        Assert.Equal(ManagedIdempotentLoopCollapse.Disabled, overrides.IdempotentLoopCollapse);
        Assert.Equal(ManagedLoopStoreForwarding.Enabled, overrides.LoopStoreForwarding);
        Assert.Equal(ManagedArrayLoopIdioms.Disabled, overrides.ArrayLoopIdioms);
        Assert.Equal(ManagedLoopVectorization.Disabled, overrides.LoopVectorization);
        Assert.Equal(ManagedPureCallReuse.Disabled, overrides.PureCallReuse);
        Assert.Equal(ManagedFieldLoadReuse.Disabled, overrides.FieldLoadReuse);
        Assert.Equal(ManagedConditionalStoreMerging.Disabled, overrides.ConditionalStoreMerging);
        Assert.Equal(ManagedInlineArrayData.Disabled, overrides.InlineArrayData);
        Assert.Equal(ManagedQuotientReuse.Disabled, overrides.QuotientReuse);
        Assert.Equal(ManagedIntegerCheckElimination.Disabled, overrides.IntegerCheckElimination);
        Assert.Equal(ManagedLoopInvariantExpressionHoisting.Disabled, overrides.LoopInvariantExpressionHoisting);
        Assert.Equal(ManagedMulticastInlineDispatch.Enabled, overrides.MulticastInlineDispatch);
        Assert.Equal(ManagedNewObjectNullCheckElimination.Disabled, overrides.NewObjectNullCheckElimination);
        Assert.Equal(ManagedLoopStrengthReduction.Disabled, overrides.LoopStrengthReduction);
        Assert.Equal(ManagedRangeBranchFolding.Enabled, overrides.RangeBranchFolding);
        Assert.Equal(ManagedUnwrittenStaticFieldFolding.Disabled, overrides.UnwrittenStaticFieldFolding);
        var request = harness.Artifacts.Request!;
        Assert.Equal("native/callbacks.o", request.CallbackObjectPath);
        Assert.Equal("layout.json", request.RuntimeLayoutPath);
        Assert.Equal("interop.json", request.InteropManifestPath);
        Assert.Equal("metadata.json", request.CompilerMetadataPath);
        Assert.Equal("app.wasm.type-symbols", request.TypeSymbolsPath);
        Assert.Equal("app.wasm.method-symbols", request.MethodSymbolsPath);
    }

    // Only Full makes the program read names; ExceptionTypeNamesOnly still writes the exception types' names for the
    // host's crash reports (a product decision, not an oversight), and None writes no sidecar at all.
    [Theory]
    [InlineData("Full", true)]
    [InlineData("ExceptionTypeNamesOnly", false)]
    public void OnlyFullMakesTheProgramReadNames(string scope, bool reads)
    {
        var harness = new Harness(entryPoint: null);

        harness.Run("Worker.dll", "-out:worker.wasm", "-target:library", $"-typenames:{scope}",
            "-typesymbols:worker.wasm.type-symbols");

        Assert.Equal(reads, harness.Sessions.Options!.EmitTypeNames);
        Assert.Equal("worker.wasm.type-symbols", harness.Artifacts.Request!.TypeSymbolsPath);
    }

    [Fact]
    public void NoneWritesNoTypeSymbols()
    {
        var harness = new Harness(entryPoint: null);

        harness.Run("Worker.dll", "-out:worker.wasm", "-target:library", "-typenames:None");

        Assert.False(harness.Sessions.Options!.EmitTypeNames);
        Assert.Null(harness.Artifacts.Request!.TypeSymbolsPath);
    }

    [Fact]
    public void NoneRejectsATypeSymbolsPath()
    {
        var harness = new Harness(entryPoint: null);

        var exception = Assert.Throws<CompilerException>(() => harness.Run(
            "Worker.dll", "-out:worker.wasm", "-target:library", "-typenames:None", "-typesymbols:worker.wasm.type-symbols"));

        Assert.Equal(DiagnosticCode.InvalidCommandLine, exception.Diagnostic.Code);
        Assert.Equal("-typenames:None writes no type-symbols sidecar; remove -typesymbols", exception.Diagnostic.Message);
        Assert.Null(harness.Sessions.Options);
    }

    [Fact]
    public void LeavesTheIntermediateDirectoryAndWasmToolsUnsetByDefault()
    {
        var harness = new Harness(entryPoint: null);

        harness.Run("Worker.dll", "-out:worker.wasm", "-target:library");

        Assert.Null(harness.Sessions.WasmTools);
        var options = harness.Sessions.Options!;
        Assert.Null(options.IntermediateOutputPath);
        Assert.False(options.EmitStackTrace);
        Assert.False(options.EmitTypeNames);
        Assert.Null(options.Collector);
        Assert.Equal(FinalWasmOptimization.Oz, options.Optimization);
    }

    [Fact]
    public void ReportsTheCommandNameAndOptions()
    {
        var command = new Harness(entryPoint: null).Command;

        Assert.Empty(command.Name);
        Assert.Same(CompileCliOptions.Names, command.Options);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var sessions = new RecordingSessionFactory(CliTestData.Compilation());
        var entryPoints = new RecordingEntryPointReader(null);
        var artifacts = new RecordingArtifactWriter();
        var overrides = new ManagedCompilerOptimizationOverridesParser();
        var modes = new ManagedOptimizationModeResolver();
        var files = new Files("list.txt", "");
        var lists = new CallReplacementListReader();
        var builds = new NetWasm.Compiler.Cli.Artifacts.HotReloadBuildFileReader(files);
        var console = new LinesConsole();
        var timings = new NwcTimingsObserver(console);
        var restarts = new RestartReporter(console);

        var places = new CompileFilePlacer();
        Assert.Throws<ArgumentNullException>("places", () => new CompileRequestReader(null!, entryPoints, overrides, modes, files, lists, builds, timings));
        Assert.Throws<ArgumentNullException>("entryPoints", () => new CompileRequestReader(places, null!, overrides, modes, files, lists, builds, timings));
        Assert.Throws<ArgumentNullException>("optimizationOverrides", () => new CompileRequestReader(places, entryPoints, null!, modes, files, lists, builds, timings));
        Assert.Throws<ArgumentNullException>("optimizationModes", () => new CompileRequestReader(places, entryPoints, overrides, null!, files, lists, builds, timings));
        Assert.Throws<ArgumentNullException>("files", () => new CompileRequestReader(places, entryPoints, overrides, modes, null!, lists, builds, timings));
        Assert.Throws<ArgumentNullException>("callReplacements", () => new CompileRequestReader(places, entryPoints, overrides, modes, files, null!, builds, timings));
        Assert.Throws<ArgumentNullException>("builds", () => new CompileRequestReader(places, entryPoints, overrides, modes, files, lists, null!, timings));
        Assert.Throws<ArgumentNullException>("timings", () => new CompileRequestReader(places, entryPoints, overrides, modes, files, lists, builds, null!));
        var requests = new CompileRequestReader(places, entryPoints, overrides, modes, files, lists, builds, timings);
        Assert.Throws<ArgumentNullException>("requests", () => new CompileCliCommand(null!, sessions, artifacts, restarts));
        Assert.Throws<ArgumentNullException>("sessions", () => new CompileCliCommand(requests, null!, artifacts, restarts));
        Assert.Throws<ArgumentNullException>("artifacts", () => new CompileCliCommand(requests, sessions, null!, restarts));
        Assert.Throws<ArgumentNullException>("restarts", () => new CompileCliCommand(requests, sessions, artifacts, null!));
    }

    [Fact]
    public void HandsTheCompileTheListedCallReplacements()
    {
        var replacement = new CallReplacement(new("App", Guid.NewGuid(), 0x06000001), 0x1a, new("Better", Guid.NewGuid(), 0x06000002));
        var harness = new Harness(entryPoint: null, files: new("calls.txt", new CallReplacementListWriter().Write([replacement])));

        harness.Run("App.dll", "-out:app.wasm", "-target:library", "-callreplacements:calls.txt");

        Assert.Equal([replacement], harness.Sessions.Options!.CallReplacements);
    }

    [Fact]
    public void WithoutAListNoCallIsReplaced()
    {
        var harness = new Harness(entryPoint: null);

        harness.Run("App.dll", "-out:app.wasm", "-target:library");

        Assert.Empty(harness.Sessions.Options!.CallReplacements);
    }

    private sealed class Files(string path, string text) : ITextFileReader
    {
        public string Read(string name)
        {
            Assert.Equal(path, name);
            return text;
        }
    }

    // -timings+ hands the compile an observer that writes one line of stage timings to nwc's output.
    [Fact]
    public void TimingsWriteOneLineOfStageTimes()
    {
        var harness = new Harness(entryPoint: null);

        harness.Run("App.dll", "-out:app.wasm", "-target:library", "-timings+");

        var observer = Assert.IsType<NwcTimingsObserver>(harness.Sessions.Options!.MetricsObserver);
        observer.Report(new CompilerMetricsReport(CompilerMetricsOutcome.Succeeded, null, TimeSpan.FromMilliseconds(1250),
            TimeSpan.FromMilliseconds(1200), TimeSpan.FromMilliseconds(50),
        [
            new(CompilerMetricStage.Metadata, TimeSpan.FromMilliseconds(100), ImmutableDictionary<string, long>.Empty),
            new(CompilerMetricStage.EarlyCutoff, TimeSpan.FromMilliseconds(40), ImmutableDictionary<string, long>.Empty),
            new(CompilerMetricStage.Analysis, TimeSpan.FromMilliseconds(1060), ImmutableDictionary<string, long>.Empty),
        ]));
        Assert.Equal(["nwc timings: metadata 100 ms, early cutoff 40 ms, analysis 1,060 ms; total 1,250 ms"], harness.Console.Lines);
    }

    [Fact]
    public void WithoutTimingsTheCompileHasNoObserver()
    {
        var harness = new Harness(entryPoint: null);

        harness.Run("App.dll", "-out:app.wasm", "-target:library");

        Assert.Null(harness.Sessions.Options!.MetricsObserver);
    }

    // Without the option the module is written whole, whatever is there.
    [Theory]
    [InlineData("-loadpatch+", "b0")]
    [InlineData("-loadpatch-", null)]
    [InlineData("-timings-", null)]
    public void TellsTheCompileWhichModuleMayStay(string option, string? expected)
    {
        var harness = new Harness(entryPoint: null, files: new("app.wasm.hot-reload.json", """{"program":"App","build":"b2","module":"b0"}"""));

        harness.Run("App.dll", "-out:app.wasm", "-target:library", option);

        Assert.Equal(expected, harness.Sessions.Options!.HotReloadBase);
    }

    // The module that may stay is the last build's. All that is kept of the compile goes by the build's assembly.
    [Fact]
    public void AnEditIsReadAndWrittenInItsOwnFolder()
    {
        const string edit = "0123456789abcdef0123456789abcdef";
        var harness = new Harness(new ManagedEntryPoint("App.Program", "Main", 0x06000001, AsyncMain), files: new("app.wasm.hot-reload.json", """{"program":"App","build":"b2","module":"b0"}"""));

        harness.Run("obj/App.dll", "-out:app.wasm", "-loadpatch+", "-editfolder:edits", $"-edit:{edit}");

        var options = harness.Sessions.Options!;
        var assembly = Path.Combine("edits", edit, "App.dll");
        Assert.Equal(("obj/App.dll", assembly, "b0"), (options.EntryAssemblyPath, options.EntryAssemblyImagePath, options.HotReloadBase));
        Assert.Equal([assembly], harness.EntryPoints.Reads);
        Assert.Equal(Path.Combine("edits", edit, "app.wasm"), harness.Artifacts.Request!.CoreModulePath);
    }

    [Fact]
    public void NoModuleMayStayWhereNoneIsKnown()
    {
        var harness = new Harness(entryPoint: null);

        harness.Run("App.dll", "-out:app.wasm", "-target:library", "-loadpatch+");

        Assert.Null(harness.Sessions.Options!.HotReloadBase);
    }

    // Once the build's files are written.
    [Fact]
    public void SaysWhyARunningAppStartsAgain()
    {
        var harness = new Harness(entryPoint: null, CliTestData.Compilation() with { RestartReason = "Shape is gone" });

        harness.Run("App.dll", "-out:app.wasm", "-target:library");

        Assert.Equal(["NetWasm: Hot reload starts the app again: Shape is gone."], harness.Console.Lines);
    }

    internal sealed class LinesConsole : IConsole
    {
        public List<string> Lines { get; } = [];

        public void WriteLine(string line) => Lines.Add(line);
    }

    private sealed class Harness
    {
        public Harness(ManagedEntryPoint? entryPoint, ManagedModuleCompilation? compilation = null, Files? files = null)
        {
            EntryPoints = new RecordingEntryPointReader(entryPoint);
            Sessions = new RecordingSessionFactory(compilation ?? CliTestData.Compilation());
            Command = new CompileCliCommand(
                new CompileRequestReader(new EditFilePlacer(new CompileFilePlacer()), EntryPoints, new ManagedCompilerOptimizationOverridesParser(), new ManagedOptimizationModeResolver(),
                    files ?? new Files("none", ""), new CallReplacementListReader(),
                    new NetWasm.Compiler.Cli.Artifacts.HotReloadBuildFileReader(files ?? new Files("app.wasm.hot-reload.json", "")), new NwcTimingsObserver(Console)),
                Sessions, Artifacts, new RestartReporter(Console));
        }

        public RecordingEntryPointReader EntryPoints { get; }
        public RecordingSessionFactory Sessions { get; }
        public RecordingArtifactWriter Artifacts { get; } = new();
        public LinesConsole Console { get; } = new();
        public CompileCliCommand Command { get; }

        public int Run(params string[] arguments) =>
            Command.Run(NwcTestArguments.Read(CompileCliOptions.Names, arguments));
    }

    private sealed class RecordingEntryPointReader(ManagedEntryPoint? entryPoint) : IManagedEntryPointReader
    {
        public List<string> Reads { get; } = [];

        public ManagedEntryPoint Read(string assemblyPath)
        {
            Reads.Add(assemblyPath);
            return entryPoint!;
        }
    }

    private sealed class RecordingSessionFactory(ManagedModuleCompilation compilation) :
        INwcCompilerSessionFactory, INwcCompilerSession
    {
        public ExternalToolCommand? WasmTools { get; private set; }
        public CompilerOptions? Options { get; private set; }
        public bool Disposed { get; private set; }

        public INwcCompilerSession Create(ExternalToolCommand? wasmTools)
        {
            WasmTools = wasmTools;
            return this;
        }

        public ManagedModuleCompilation Compile(CompilerOptions options)
        {
            Options = options;
            return compilation;
        }

        public void Dispose() => Disposed = true;
    }

    private sealed class RecordingArtifactWriter : ICompilerArtifactWriter
    {
        public CompilerArtifactWriteRequest? Request { get; private set; }

        public void Write(CompilerArtifactWriteRequest request) => Request = request;
    }
}
