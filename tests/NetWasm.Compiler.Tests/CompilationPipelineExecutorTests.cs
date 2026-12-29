// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.EntryPoints;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Pipeline.Warnings;
using NetWasm.Compiler.StackTraces;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Tests;

public sealed class CompilationPipelineExecutorTests
{
    // Reference views and original contracts cleared to default load as none.
    [Fact]
    public void DefaultReferenceViewsLoadAsNone()
    {
        var fixture = new Fixture(WasmTarget.Wasm32);
        var options = fixture.Options(false, 0) with
        {
            MetadataReferencePaths = default,
            OriginalContractReferencePaths = default,
        };

        fixture.Executor.Execute(options);

        var load = fixture.Arguments("metadata-load");
        Assert.Empty(Assert.IsType<ImmutableArray<string>>(load[3]));
        Assert.Empty(Assert.IsType<ImmutableArray<string>>(load[4]));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, false, 0)]
    [InlineData(WasmTarget.Wasm32, false, 1)]
    [InlineData(WasmTarget.Wasm32, false, 2)]
    [InlineData(WasmTarget.Wasm32, true, 0)]
    [InlineData(WasmTarget.Wasm32, true, 1)]
    [InlineData(WasmTarget.Wasm32, true, 2)]
    [InlineData(WasmTarget.Wasm64, false, 0)]
    [InlineData(WasmTarget.Wasm64, false, 1)]
    [InlineData(WasmTarget.Wasm64, false, 2)]
    [InlineData(WasmTarget.Wasm64, true, 0)]
    [InlineData(WasmTarget.Wasm64, true, 1)]
    [InlineData(WasmTarget.Wasm64, true, 2)]
    public void ExecutePreservesEmissionFactsAcrossBindingAndDisposesTheMetadataLease(
        WasmTarget width, bool metrics, int aliases)
    {
        var fixture = new Fixture(width);
        var executor = Assert.IsAssignableFrom<ICompilationPipelineExecutor>(fixture.Executor);
        var options = fixture.Options(metrics, aliases) with
        {
            MetadataReferencePaths = ["contract-view.dll"],
            OriginalContractReferencePaths = ["original-contract.dll"],
        };

        var outcome = executor.Execute(options);
        var result = outcome.Full!;
        Assert.Same(result.ApplicationModule, outcome.Module.ApplicationModule);

        Assert.Same(fixture.Emission.Result.Module, result.ApplicationModule);
        Assert.Same(fixture.Program, result.Program);
        Assert.Same(fixture.Layouts.Snapshot, result.Layouts);
        Assert.Same(fixture.Manifest, result.InteropManifest);
        Assert.Equal(fixture.Emission.Result.StaticDataEnd, result.StaticDataEnd);
        Assert.Equal(fixture.Emission.Result.NativeImports.ToArray(), result.NativeImports.ToArray());
        Assert.Equal(fixture.Emission.Result.FunctionImports.ToArray(), result.FunctionImports.ToArray());
        Assert.Equal(fixture.Emission.Result.RuntimeFeatures.ToArray(), result.RuntimeFeatures.ToArray());
        Assert.Equal(Fixture.SuccessOrder(metrics), fixture.Calls
            .Where(call => call.Capability is not ("progress" or "metric-stage" or "metric-counter"))
            .Select(call => call.Capability));
        var load = fixture.Arguments("metadata-load");
        Assert.Equal(options.EntryAssemblyPath, load[0]);
        Assert.Equal(options.ReferencePaths, Assert.IsType<ImmutableArray<string>>(load[1]));
        Assert.Equal(aliases == 2 ? options.ReferenceAssemblyAliases : null, load[2]);
        Assert.Equal(options.MetadataReferencePaths, Assert.IsType<ImmutableArray<string>>(load[3]));
        Assert.Equal(options.OriginalContractReferencePaths, Assert.IsType<ImmutableArray<string>>(load[4]));
        Assert.Same(fixture.Metadata, fixture.Arguments("metadata-stage")[1]);
        Assert.Equal(width, fixture.Arguments("layouts")[2]);
        Assert.Same(options, fixture.Arguments("emission-artifact")[0]);
        Assert.Equal(result.ApplicationModule, Assert.IsType<byte[]>(fixture.Arguments("emission-artifact")[1]));
        var emission = fixture.Arguments("emission");
        Assert.Same(fixture.Metadata, emission[0]);
        Assert.Same(fixture.Prepared, emission[1]);
        Assert.Same(fixture.Program, Assert.IsType<CompilationAnalysis>(emission[2]).Program);
        Assert.Same(fixture.Layouts, emission[3]);
        Assert.Same(options, emission[4]);
        var bound = Assert.IsType<CompilationResult>(fixture.Arguments("symbol-binding")[0]);
        Assert.NotSame(bound, fixture.SymbolBoundResult);
        Assert.Same(fixture.SymbolBoundResult, result);
        Assert.Same(fixture.Emission.TypeSymbols, fixture.Arguments("symbol-binding")[1]);
        Assert.Equal(fixture.Emission.Result.BuildId, fixture.Arguments("symbol-binding")[2]);
        Assert.Equal(fixture.Emission.Result.StackTraceSymbols,
            Assert.IsType<ImmutableArray<WasmStackTraceSymbol>>(fixture.Arguments("symbol-binding")[3]));
        Assert.Equal(metrics ? 1 : 0, fixture.Calls.Count(call => call.Capability == "trace"));
        Assert.Equal(metrics ? 1 : 0, fixture.Calls.Count(call => call.Capability == "metrics-create"));
        if (metrics)
        {
            Assert.Equal(new object?[] { CompilerMetricsOutcome.Succeeded, null }, fixture.Arguments("metric-complete"));
            Assert.Same(options.MetricsObserver, fixture.Arguments("metrics-create")[0]);
            Assert.Contains(fixture.Calls, call => call.Capability == "metric-counter" &&
                Equals(call.Arguments[0], "moduleBytes") && Equals(call.Arguments[1], (long)result.ApplicationModule.Length));
        }
        else
            Assert.DoesNotContain(fixture.Calls, call => call.Capability.StartsWith("metric-", StringComparison.Ordinal));
        Assert.Equal(Enum.GetValues<CompilerProgressStage>().Where(stage => stage != CompilerProgressStage.Failed),
            fixture.Calls.Where(call => call.Capability == "progress")
                .Select(call => Assert.IsType<CompilerProgressStage>(call.Arguments[0])));
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public void ExecuteDisposesTheLeaseAndReportsTheOriginalFailureOutcomeEvenWhenFailureWritingThrows(
        bool metrics, bool canceled, bool writerThrows)
    {
        var fixture = new Fixture(WasmTarget.Wasm32)
        {
            FailureAt = "emission",
            Failure = canceled ? new OperationCanceledException() : new InvalidOperationException("emission failure"),
            FailureWriterThrows = writerThrows,
        };
        var executor = Assert.IsAssignableFrom<ICompilationPipelineExecutor>(fixture.Executor);

        var failure = Record.Exception(() => executor.Execute(fixture.Options(metrics, 0)));

        Assert.Same(writerThrows ? fixture.WriterFailure : fixture.Failure, failure);
        var stages = fixture.Calls.Where(call => call.Capability == "progress")
            .Select(call => Assert.IsType<CompilerProgressStage>(call.Arguments[0])).ToArray();
        Assert.Equal(CompilerProgressStage.Failed, stages[^1]);
        Assert.DoesNotContain(CompilerProgressStage.Complete, stages);
        Assert.Single(fixture.Calls, call => call.Capability == "lease-dispose");
        Assert.DoesNotContain(fixture.Calls, call => call.Capability is "success-artifact" or "symbol-binding");
        var writing = fixture.Arguments("failure-artifact");
        Assert.Equal("emission", writing[1]);
        Assert.Same(fixture.Failure, writing[2]);
        if (metrics)
            Assert.Equal(new object?[] { canceled ? CompilerMetricsOutcome.Canceled : CompilerMetricsOutcome.Failed, "emission" },
                fixture.Arguments("metric-complete"));
        else
            Assert.DoesNotContain(fixture.Calls, call => call.Capability.StartsWith("metric-", StringComparison.Ordinal));
    }

    [Fact]
    public void ExecuteRejectsNullOptionsBeforeAnyCapabilityRuns()
    {
        var fixture = new Fixture(WasmTarget.Wasm32);
        var executor = Assert.IsAssignableFrom<ICompilationPipelineExecutor>(fixture.Executor);

        Assert.Throws<ArgumentNullException>(() => executor.Execute(null!));

        Assert.Empty(fixture.Calls);
    }

    // The same program as the last compile's, or the first compile of it.
    private static CompilationInputObservation Observation(bool first = false)
    {
        var program = new NetWasm.Compiler.Metadata.Inputs.CompilationInputs([new("App", new(1, 1), null)]);
        return new("units", first ? NetWasm.Compiler.Metadata.Inputs.CompilationInputs.Empty : program, program, new([], 0));
    }

    // The last compile's module patched, with the facts it kept.
    private static EarlyCutoffEmission Served(Fixture fixture, byte[]? typeSymbols) =>
        new([9, 9], 1, "early cutoff: patched 1 of the last compile's functions\n")
        {
            Kept = new([9, 9], [], [], []),
            Facts = new("", 96, fixture.Manifest, [], [], null, false, typeSymbols, [5]),
        };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AServedCompileIsTheLastCompilesModuleWithTheFactsItKept(bool metrics)
    {
        var plain = new Fixture(WasmTarget.Wasm32);
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), Served(plain, [7]));

        var outcome = fixture.Executor.Execute(fixture.Options(metrics, 0), serveFromLastCompile: true);

        Assert.True(outcome.Module.PatchedLastCompile);
        Assert.Equal([9, 9], outcome.Module.ApplicationModule);
        // The patched module names its types and methods as the last compile did.
        Assert.Equal([7], outcome.Module.TypeSymbols!.Bytes);
        Assert.Equal([5], outcome.Module.MethodSymbols!.Bytes);
        Assert.Contains(fixture.Calls, call => call.Capability == "kept-commit");
        Assert.Equal(metrics, fixture.Calls.Any(call => call.Capability == "metric-complete"));
    }

    // Its facts keep no type-symbols sidecar, which every compile writes: it runs in full.
    [Fact]
    public void AServedCompileWhoseFactsKeepNoSidecarsRunsInFull()
    {
        var plain = new Fixture(WasmTarget.Wasm32);
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), Served(plain, null));

        var outcome = fixture.Executor.Execute(fixture.Options(false, 0), serveFromLastCompile: true);

        Assert.False(outcome.Module.PatchedLastCompile);
        Assert.Same(fixture.Emission.Result.Module, outcome.Module.ApplicationModule);
    }

    // An edit the last compile's units cannot serve is compiled as the running program, whose place its module takes.
    [Fact]
    public void AnEditTheCutoffDeclinesCompilesAsTheRunningProgram()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), Declined);

        var outcome = fixture.Executor.Execute(HotReload(fixture), serveFromLastCompile: true);

        Assert.Same(fixture.Emission.Result.Module, outcome.Module.ApplicationModule);
        Assert.Same(fixture.RunningPreparation, Preparation(Assert.Single(fixture.Calls, call => call.Capability == "analysis")));
        Assert.Null(outcome.Module.RestartReason);
        Assert.DoesNotContain("starts again", Account(fixture), StringComparison.Ordinal);
    }

    [Fact]
    public void AnEditTheRunningProgramCannotTakeStartsItAgain()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), Declined, unread: "a class is gone");

        var outcome = fixture.Executor.Execute(HotReload(fixture), serveFromLastCompile: true);

        Assert.Same(fixture.Emission.Result.Module, outcome.Module.ApplicationModule);
        Assert.Same(fixture.Prepared, Preparation(Assert.Single(fixture.Calls, call => call.Capability == "analysis")));
        Assert.Equal("a class is gone", outcome.Module.RestartReason);
        Assert.Contains("early cutoff: declined (an edit)\nrunning program: starts again (a class is gone)\n", Account(fixture), StringComparison.Ordinal);
    }

    // A loaded compiler leaves the edit to the nwc that asked, and has written nothing.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACompilerThatServesEditsStopsWhereAFullCompileWouldStart(bool detected)
    {
        var fixture = new Fixture(WasmTarget.Wasm32, detected ? Observation() : null, Declined, fullCompiles: new RefusingFullCompileAdmitter());

        Assert.Throws<FullCompileNeededException>(() => fixture.Executor.Execute(HotReload(fixture), serveFromLastCompile: true));

        Assert.DoesNotContain(fixture.Calls, static call => call.Capability is "whole-compile" or "analysis" or "emission" or "emission-artifact" or "success-artifact" or "kept-drop");
    }

    // Whatever the fast path gave, an edit it does not serve is told of before the work starts: one it declined, one the running program
    // starts again for, and a module that nothing can keep.
    [Theory]
    [InlineData("declined")]
    [InlineData("starts again")]
    [InlineData("not kept")]
    public void NoEditIsCompiledWholeInSilence(string way)
    {
        var cutoff = way == "not kept" ? Served(new Fixture(WasmTarget.Wasm32), null) : Declined;
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), cutoff, unread: way == "starts again" ? "a class is gone" : null);

        var options = HotReload(fixture);

        fixture.Executor.Execute(options, serveFromLastCompile: true);

        var told = Assert.Single(fixture.Calls, static call => call.Capability == "whole-compile");
        Assert.Same(options, told.Arguments[0]);
        Assert.False(((NetWasm.Compiler.Metadata.Inputs.CompilationInputs)told.Arguments[1]!).Assemblies.IsEmpty);
        Assert.Same(cutoff, told.Arguments[2]);
        Assert.True(fixture.Calls.IndexOf(told) < fixture.Calls.FindIndex(static call => call.Capability == "analysis"));
    }

    [Fact]
    public void ACompilerThatServesEditsAnswersOneTheLastCompileServes()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), Served(new Fixture(WasmTarget.Wasm32), [7]), fullCompiles: new RefusingFullCompileAdmitter());

        Assert.Equal([9, 9], fixture.Executor.Execute(fixture.Options(false, 0), serveFromLastCompile: true).Module.ApplicationModule);
        Assert.DoesNotContain(fixture.Calls, static call => call.Capability == "whole-compile");
    }

    // Nothing runs yet, so nothing starts again.
    [Fact]
    public void TheFirstCompileSaysNothingAboutARunningProgram()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(first: true), Declined, unread: "a class is gone");

        var outcome = fixture.Executor.Execute(HotReload(fixture), serveFromLastCompile: true);

        Assert.Same(fixture.Emission.Result.Module, outcome.Module.ApplicationModule);
        Assert.Null(outcome.Module.RestartReason);
        Assert.Contains("early cutoff: declined (an edit)\n", Account(fixture), StringComparison.Ordinal);
        Assert.DoesNotContain("running program", Account(fixture), StringComparison.Ordinal);
    }

    // Found once the program is compiled: it is compiled again as a program that starts.
    [Fact]
    public void AProgramThatDoesNotFitTheRunningOneIsCompiledAgain()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), Declined);
        fixture.Obstacles.Enqueue(new NetWasm.Compiler.Pipeline.HotReload.RunningProgramObstacleException("a table is full"));

        var outcome = fixture.Executor.Execute(HotReload(fixture), serveFromLastCompile: true);

        Assert.Same(fixture.Emission.Result.Module, outcome.Module.ApplicationModule);
        Assert.Equal([fixture.RunningPreparation, fixture.Prepared],
            fixture.Calls.Where(static call => call.Capability == "analysis").Select(Preparation), ReferenceEqualityComparer.Instance);
        Assert.Contains("running program: starts again (a table is full)\n", Account(fixture), StringComparison.Ordinal);
    }

    // Any other failure is the program's own.
    [Fact]
    public void ACompileOfTheRunningProgramReportsItsOwnFailure()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), Declined);
        fixture.Obstacles.Enqueue(new InvalidOperationException("emission failed"));

        var failure = Assert.ThrowsAny<Exception>(() => fixture.Executor.Execute(HotReload(fixture), serveFromLastCompile: true));

        Assert.Contains("emission failed", failure.ToString(), StringComparison.Ordinal);
        Assert.Single(fixture.Calls, call => call.Capability == "analysis");
    }

    [Fact]
    public void ACompileThatStartsFromTheLastProgramNeedsNoAnalysis()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), startsFromKept: true);

        fixture.Executor.Execute(fixture.Options(false, 0));

        Assert.DoesNotContain(fixture.Calls, static call => call.Capability == "analysis");
        Assert.EndsWith("analysis: from the last compile's program\n", Account(fixture), StringComparison.Ordinal);

        var whole = new Fixture(WasmTarget.Wasm32, Observation());
        whole.Executor.Execute(whole.Options(false, 0));
        Assert.EndsWith("analysis: every method (an edit adds a type)\n", Account(whole), StringComparison.Ordinal);
    }

    // Told before the program is laid out, where a compile that fails still tells them; one that starts from the last program may
    // start over, so it tells them last.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryCompileTellsItsWarningsOnceAndKeepsThem(bool startsFromKept)
    {
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), startsFromKept: startsFromKept);

        var outcome = fixture.Executor.Execute(fixture.Options(false, 0));

        Assert.Same(fixture.Program, fixture.Arguments("warnings")[0]);
        Assert.Equal(Warnings, Assert.IsType<ImmutableArray<ProgramWarning>>(fixture.Arguments("warned")[0]));
        Assert.Equal(Warnings, outcome.Module.Warnings);
        var order = fixture.Calls.Select(static call => call.Capability).ToList();
        Assert.Equal(startsFromKept, order.IndexOf("warned") > order.IndexOf("emission"));
    }

    // Found once the program is laid out or written: every method is analyzed then.
    [Fact]
    public void AnErrorIsReportedAsAWholeAnalysisFindsIt()
    {
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), startsFromKept: true);
        var error = Error("no such method");
        fixture.Obstacles.Enqueue(error);

        var outcome = fixture.Executor.Execute(fixture.Options(false, 0));

        Assert.Same(fixture.Emission.Result.Module, outcome.Module.ApplicationModule);
        Assert.Single(fixture.Calls, static call => call.Capability == "analysis");
        Assert.Single(fixture.Calls, static call => call.Capability == "warned");
        Assert.EndsWith($"analysis: every method ({error.Message})\n", Account(fixture), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnotherFailureIsNotTriedAgain(bool startsFromKept)
    {
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), startsFromKept: startsFromKept);
        fixture.Obstacles.Enqueue(startsFromKept ? new InvalidOperationException("emission failed") : Error("emission failed"));

        var failure = Assert.ThrowsAny<Exception>(() => fixture.Executor.Execute(fixture.Options(false, 0)));

        Assert.Contains("emission failed", failure.ToString(), StringComparison.Ordinal);
        Assert.Equal(startsFromKept ? 0 : 1, fixture.Calls.Count(static call => call.Capability == "analysis"));
    }

    private static CompilerException Error(string message) => new(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, message));

    private static EarlyCutoffEmission Declined => new(null, 0, "early cutoff: declined (an edit)\n");

    private static CompilerOptions HotReload(Fixture fixture) =>
        fixture.Options(false, 0) with { HotReloadAssemblies = [fixture.Program.EntryPoint!.Key.Assembly.Name] };

    private static CompilationPreparation Preparation((string Capability, object?[] Arguments) call) =>
        Assert.Single(call.Arguments.OfType<CompilationPreparation>());

    // What the build says about how it was served.
    private static string Account(Fixture fixture) =>
        Assert.Single(fixture.Arguments("inputs-record").OfType<CompilationInputObservation>()).Report;

    // Without detected inputs there is no cutoff to verify: the compile runs in full.
    [Fact]
    public void VerificationWithoutACutoffCompilesInFull()
    {
        var fixture = new Fixture(WasmTarget.Wasm32);

        var outcome = fixture.Executor.Execute(fixture.Options(false, 0) with { VerifyCompiledUnits = true });

        Assert.Same(fixture.Emission.Result.Module, outcome.Module.ApplicationModule);
    }

    // Verification proves the cutoff against the full compile: one that declined, or patched
    // the module the full compile emits, passes.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VerificationPassesACutoffThatDeclinedOrPatchedTheSameModule(bool patched)
    {
        var plain = new Fixture(WasmTarget.Wasm32);
        var cutoff = patched
            ? Served(plain, [7]) with { Module = plain.Emission.Result.Module }
            : new EarlyCutoffEmission(null, 0, "early cutoff: declined (an edit)\n");
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), cutoff);

        var outcome = fixture.Executor.Execute(fixture.Options(false, 0) with { VerifyCompiledUnits = true });

        Assert.Same(fixture.Emission.Result.Module, outcome.Module.ApplicationModule);
    }

    // Verification proves the cutoff against the full compile: a patched module that differs fails.
    [Fact]
    public void VerificationFailsACutoffThatPatchedAnotherModule()
    {
        var plain = new Fixture(WasmTarget.Wasm32);
        var fixture = new Fixture(WasmTarget.Wasm32, Observation(), Served(plain, [7]));

        var failure = Assert.Throws<InvalidOperationException>(() =>
            fixture.Executor.Execute(fixture.Options(false, 0) with { VerifyCompiledUnits = true }));

        Assert.StartsWith("The early cutoff patched a module that differs from the full compile's at byte 0",
            failure.Message, StringComparison.Ordinal);
    }

    private static readonly ImmutableArray<ProgramWarning> Warnings = [new(DiagnosticCode.MissingApi, "Unit.M()", "a member is missing")];

    private sealed class Fixture
    {
        // With inputs and a cutoff, the compile is one the last compile's units may serve.
        public Fixture(WasmTarget width, CompilationInputObservation? inputs = null, EarlyCutoffEmission? cutoff = null, string? unread = null, bool startsFromKept = false,
            IFullCompileAdmitter? fullCompiles = null)
        {
            var assembly = new AssemblyIdentity("PipelineUnitTests");
            var entry = new MethodDefinitionModel(new(assembly, 0x06000001), new(assembly, 0x02000001),
                "Run", true, MethodSignatureModel.Create(CliValueKind.Void), 0);
            // Passive command input. Builders are substituted, so no CFG or
            // compiler algorithm is needed to construct the program fixture.
            Program = new(entry, ProgramCollections.EmptyDictionary<EntityKey, NetWasm.Compiler.ControlFlow.ManagedMethodBody>(), [], [], [], [], [], [], [], [], []);
            Metadata = new([], Program.EntryPoint!.Key.Assembly, [], [], []);
            Prepared = new(
                ComponentBoundaryContract.Empty,
                new(Program.EntryPoint!, []),
                [],
                ReachabilityRoots.Empty,
                null,
                null,
                new WasmOptimizationSettings(
                    FinalWasmOptimization.Oz,
                    ManagedOptimizationMode.Size,
                    WasmInlineAnnotationSelection.SizeAware,
                    WasmInlineAnnotationSelection.SizeAware),
                PlatformWorldCapabilities.Of(false, false, false));
            RunningPreparation = Prepared with { };
            var target = width == WasmTarget.Wasm32 ? WasmTargetLayout.Wasm32 : WasmTargetLayout.Wasm64;
            var types = new ManagedTypeLayouts([], [], [], [], new(), target, 0, 0, 0, 0);
            var data = new ManagedStaticData(96, [], [], [], [], [], [], [], [], []);
            Layouts = new(new ManagedLayoutSnapshot(types, data));
            Manifest = new(1, width == WasmTarget.Wasm32 ? "wasm32" : "wasm64", new(0, 1, 8),
                new(target.ObjectReferenceSize, 0, 0, 0, 0, 0, 0), [], []);
            Emission = new(new([], []), new([], [], []), readsTypeNames: false, new(new WasmModuleEmissionResult([41, 42], 96, [], [new(1, "entry")])
            {
                NativeImports = [new("library", "entry", [width == WasmTarget.Wasm32 ? WasmValueType.I32 : WasmValueType.I64], WasmValueType.F64)],
                FunctionImports = [new("host", "read", WasmFunctionType.Create(CliValueKind.I4))],
                RuntimeFeatures = [NetWasmRuntimeFeatureIds.LocalTime],
                BuildId = new string('b', 32),
                FunctionIndices = new([], [], [], []),
                Parts = new([], [], [], 96),
            }), new() { NextAddress = 96, EndAddress = 200, NextFunction = 2, EndFunction = 20 }, NoRuntimeIntrinsics.Instance);
            var lease = Capability<IMetadataCompilationLease>("lease", invoke: (method, _) =>
            {
                Calls.Add((method.Name == "Dispose" ? "lease-dispose" : "lease-snapshot", []));
                return method.Name == "get_Snapshot" ? Metadata : null;
            });
            var metrics = new CompilationMetricsRequest(Capability<ICompilationMetricStageStarter>("metric-stage"),
                Capability<ICompilationMetricCounterRecorder>("metric-counter"), Capability<ICompilationMetricReportCompleter>("metric-complete"));
            var progress = Capability<ICompilerProgressReporter>("progress");
            var preparation = Capability<ICompilationPreparationBuilder>("prepare", Prepared);
            var analysis = Capability<ICompilationAnalysisBuilder>("analysis", new CompilationAnalysis(Program));
            var emissionArtifacts = new RecordingEmissionArtifacts((options, bytes) => Calls.Add(("emission-artifact", [options, bytes])));
            var inputRecorder = Capability<ICompilationInputRecorder>("inputs-record");
            var dropper = Capability<IKeptCompileDropper>("kept-drop");
            var keptCompiles = new KeptCompileWriter(cutoff is null ? new NoKeptCompiles() : new RecordingKeptCompiles(Calls), new KeepObstacleReader(), dropper);
            Executor = new(
                Capability<ICompilationMetricsRequestFactory>("metrics-create", metrics),
                progress,
                Capability<ICompilerInitialDiagnosticArtifactWriter>("initial-artifact"),
                Capability<ILastCompilationInputReader>("inputs-last", invoke: (_, _) =>
                    inputs is null ? null : new LastCompilationInputs("units", NetWasm.Compiler.Metadata.Inputs.CompilationInputs.Empty)),
                new NetWasm.Compiler.Pipeline.HotReload.KeptDefinitionSelector(),
                new ProgramMetadataOpener(
                    Capability<IMetadataCompilationLoader>("metadata-load", lease),
                    new NativeImportBinderFactory(),
                    new NativeVariadicCallPlannerFactory(new NetWasm.Compiler.Interop.NativeArchiveFunctionTypeReader()),
                    new CallReplacementApplier(Capability<ICallReplacementResolverFactory>("call-replacements"))),
                new ProgramMetadataStage(
                    Capability<ICompilationMetadataStage>("metadata-stage"),
                    Capability<ICompilationInputDetector>("inputs-detect", invoke: (_, _) => inputs),
                    Capability<ISymbolFormatterFactory>("symbols", ValidationTestData.Symbols()),
                    progress,
                    new CompilationRunCounter()),
                new CompilationEntryStage(
                    new NetWasm.Compiler.Splitting.CodeSplittingHostValidator(),
                    preparation,
                    Capability<ICompilerEntryDiagnosticArtifactWriter>("entry-artifact"),
                    progress,
                    new CompilationStageStarter(),
                    new CompilationRunCounter()),
                cutoff is null ? new NoEarlyCutoff() : new FixedEarlyCutoff(cutoff),
                Capability<NetWasm.Compiler.Pipeline.HotReload.IRunningProgramPreparer>("running", unread is null
                    ? (CutoffFinding<CompilationPreparation>)RunningPreparation
                    : CutoffFinding<CompilationPreparation>.Blocked(unread)),
                new PatchedCompilationKeeper(keptCompiles, inputRecorder, emissionArtifacts),
                new CompilationAnalysisStage(
                    Capability<NetWasm.Compiler.Pipeline.Barebones.IBarebonesProgramChecker>("barebones"),
                    new ProgramAnalysisStage(
                        EmissionFixtures.Fake<IKeptProgramAnalyzer>((_, _) => startsFromKept
                            ? (CutoffFinding<ReachableProgram>)Program
                            : CutoffFinding<ReachableProgram>.Blocked("an edit adds a type")),
                        analysis,
                        StageFixtures.Silent<IKeptProgramVerifier>(), StageFixtures.Silent<IProgramMetadataServicesFactory>()),
                    new ImportParityChecker(preparation, analysis, new ImportParityVerifier(), new ManagedOptimizationModeResolver()),
                    Capability<NetWasm.Compiler.Splitting.ICodeSplittingPartitioner>("split"),
                    Capability<ICompilerProgramDiagnosticArtifactWriter>("program-artifact"),
                    progress,
                    new CompilationStageStarter(),
                    new CompilationRunCounter()),
                new UnusedEventLoopRemover(Capability<IFieldRepositoryFactory>("fields")),
                new CompilationLayoutStage(
                    Capability<ICompilationLayoutBuilder>("layouts", Layouts),
                    Capability<ICompilerLayoutDiagnosticArtifactWriter>("layout-artifact"),
                    progress,
                    new CompilationStageStarter(),
                    new CompilationRunCounter()),
                new NoCompiledUnits(Calls),
                new CompilationRootMapStage(
                    Capability<ICompilationRootMapBuilder>("roots", Program),
                    Capability<ICompilerRootMapDiagnosticArtifactWriter>("root-artifact"),
                    progress,
                    new CompilationRunCounter()),
                new CompilationEmissionStage(
                    Capability<ICompilationEmissionBuilder>("emission", invoke: (_, _) =>
                        Obstacles.TryDequeue(out var obstacle) ? throw obstacle : Emission),
                    new EarlyCutoffVerifier(),
                    Capability<NetWasm.Compiler.Splitting.ICodeSplittingModuleCutter>("split-cut"),
                    Capability<NetWasm.Compiler.Pipeline.Barebones.IBarebonesLibraryLinker>("barebones-link"),
                    Capability<NetWasm.Compiler.Pipeline.Barebones.IBarebonesModuleOptimizer>("barebones-optimize"),
                    progress,
                    new CompilationStageStarter(),
                    new CompilationRunCounter()),
                new EmittedProgramReportStage(
                    Capability<ICompilationComplexityStage>("complexity"),
                    emissionArtifacts,
                    Capability<ICompilationDiagnosticTraceStage>("trace"),
                    progress,
                    new CompilationStageStarter()),
                new InteropManifestStage(
                    Capability<IHostInteropManifestBuilder>("manifest", Manifest),
                    progress,
                    new CompilationStageStarter()),
                Capability<ICompilerSuccessDiagnosticArtifactWriter>("success-artifact"),
                new CompilationResultStage(
                    Capability<NetWasm.Compiler.Symbols.ICompilationSymbolSidecarBinder>("symbol-binding", invoke: (_, args) =>
                        SymbolBoundResult = Assert.IsType<CompilationResult>(args[0]) with { }),
                    new NetWasm.Compiler.Pipeline.HotReload.SlottedFunctionSelector([new NetWasm.Compiler.Pipeline.HotReload.InlineDispatchCallerFinder()]),
                    new NetWasm.Compiler.Pipeline.HotReload.PatchLedgerOpener(),
                    new CompilationStageStarter(),
                    new CompilationRunCounter()),
                new CompilationKeeper(inputRecorder, keptCompiles, dropper, new CompilationOptionsFingerprinter(), new JSHostModuleImportFinder(),
                    EmissionFixtures.Fake<IKeptProgramRecorder>(static (_, _) => ImmutableArray<ReadOnlyMemory<byte>>.Empty)),
                Capability<IProgramWarningCollector>("warnings", Warnings),
                Capability<IProgramWarningReporter>("warned"),
                new CompilationFailureReporter(
                    new NetWasm.Compiler.Analysis.CompilerDiagnosticDependencyPathBinder(),
                    new CompilerDiagnosticOriginBinder(),
                    Capability<ICompilerFailureDiagnosticArtifactWriter>("failure-artifact"),
                    progress),
                new CompilationStageStarter(),
                new CompilationRunCounter(),
                fullCompiles ?? new FullCompileAdmitter(),
                Capability<IWholeCompileReporter>("whole-compile"));
        }

        public CompilationPipelineExecutor Executor { get; }
        public ReachableProgram Program { get; }
        public MetadataCompilationSnapshot Metadata { get; }
        public CompilationPreparation Prepared { get; }
        // What an edit's compile of the running program starts from.
        public CompilationPreparation RunningPreparation { get; }
        public CompilationLayouts Layouts { get; }
        public CompilationEmission Emission { get; }
        public HostInteropManifest Manifest { get; }
        public CompilationResult? SymbolBoundResult { get; private set; }
        public List<(string Capability, object?[] Arguments)> Calls { get; } = [];
        // Each stops one emission, in this order.
        public Queue<Exception> Obstacles { get; } = [];
        public string? FailureAt { get; init; }
        public Exception Failure { get; init; } = new InvalidOperationException("capability failure");
        public bool FailureWriterThrows { get; init; }
        public InvalidOperationException WriterFailure { get; } = new("failure writer failure");

        public CompilerOptions Options(bool metrics, int aliases) => new("memory/app.dll", ["memory/reference.dll"], "Entry", "Run", [],
            Layouts.Snapshot.Target.Target, DiagnosticTracePath: metrics ? "memory/trace" : null,
            ReferenceAssemblyAliases: aliases switch
            {
                0 => null,
                1 => ImmutableDictionary<string, string>.Empty,
                _ => ImmutableDictionary<string, string>.Empty.Add("Reference", "Canonical"),
            }, MetricsObserver: metrics ? Capability<ICompilerMetricsObserver>("observer") : null);

        public object?[] Arguments(string capability) => Assert.Single(Calls, call => call.Capability == capability).Arguments;

        public static IEnumerable<string> SuccessOrder(bool metrics)
        {
            if (metrics)
                yield return "metrics-create";
            yield return "initial-artifact";
            yield return "inputs-last";
            yield return "metadata-load";
            yield return "lease";
            yield return "lease-snapshot";
            yield return "metadata-stage";
            yield return "symbols";
            yield return "prepare";
            yield return "entry-artifact";
            yield return "barebones";
            yield return "analysis";
            yield return "program-artifact";
            yield return "warnings";
            yield return "warned";
            yield return "layouts";
            yield return "layout-artifact";
            yield return "units-open";
            yield return "roots";
            yield return "root-artifact";
            yield return "emission";
            yield return "complexity";
            yield return "emission-artifact";
            if (metrics)
                yield return "trace";
            yield return "manifest";
            yield return "success-artifact";
            yield return "symbol-binding";
            yield return "inputs-record";
            yield return "lease";
            yield return "lease-dispose";
            if (metrics)
                yield return "metric-complete";
        }

        // Without units there is no compile to keep.
        private sealed class NoKeptCompiles : NetWasm.Compiler.Wasm.Units.IUnitKeptCompileCommitter
        {
            public void Commit(string location, NetWasm.Compiler.Wasm.Units.UnitKeptCompile kept) =>
                throw new InvalidOperationException("A compile was kept without units.");
        }

        private sealed class RecordingKeptCompiles(List<(string Capability, object?[] Arguments)> calls)
            : NetWasm.Compiler.Wasm.Units.IUnitKeptCompileCommitter
        {
            public void Commit(string location, NetWasm.Compiler.Wasm.Units.UnitKeptCompile kept) =>
                calls.Add(("kept-commit", [location, kept]));
        }

        private sealed class FixedEarlyCutoff(EarlyCutoffEmission emission) : IEarlyCutoffEmitter
        {
            public EarlyCutoffEmission Emit(EarlyCutoffRequest request) => emission;
        }

        // Without detected inputs the pipeline never asks for the early cutoff.
        private sealed class NoEarlyCutoff : IEarlyCutoffEmitter
        {
            public EarlyCutoffEmission Emit(EarlyCutoffRequest request) =>
                throw new InvalidOperationException("The early cutoff was asked without detected inputs.");
        }

        private sealed class NoCompiledUnits(List<(string Capability, object?[] Arguments)> calls) : ICompiledUnitStateFactory
        {
            public NetWasm.Compiler.Wasm.Units.CompiledUnitState? Create(
                CompilerOptions options,
                MetadataCompilationSnapshot metadata,
                CompilationInputObservation? inputs,
                ReachableProgram program,
                NetWasm.Compiler.ComponentModel.Optimization.BranchPrefixDuplicationPolicy branchPrefixDuplication,
                NetWasm.Compiler.ComponentModel.Optimization.DispatcherEliminationPolicy dispatcherElimination,
                NetWasm.Compiler.Wasm.Units.UnitKeptCompile? servedFrom)
            {
                calls.Add(("units-open", [options, metadata, inputs, program, branchPrefixDuplication, dispatcherElimination,
                    servedFrom]));
                return null;
            }
        }

        private T Capability<T>(string name, object? result = null, Func<MethodInfo, object?[], object?>? invoke = null) where T : class
        {
            var capability = DispatchProxy.Create<T, RecordingCapability>();
            ((RecordingCapability)(object)capability).InvokeCapability = (method, args) =>
            {
                Calls.Add((name, args));
                if (FailureAt == name)
                    throw Failure;
                if (name == "failure-artifact" && FailureWriterThrows)
                    throw WriterFailure;
                if (invoke is not null)
                    return invoke(method, args);
                if (method.ReturnType != typeof(void) && result is null)
                    throw new InvalidOperationException("unexpected capability result");
                return result;
            };
            return capability;
        }
    }

    // A span cannot be boxed by DispatchProxy. Keep this boundary strongly typed.
    private sealed class RecordingEmissionArtifacts(Action<CompilerOptions, byte[]> record) : ICompilerEmissionDiagnosticArtifactWriter
    {
        public void WriteEmission(CompilerOptions options, ReadOnlySpan<byte> bytes) => record(options, bytes.ToArray());
    }

    // Desktop-only in-memory interface doubles, never part of emitted code.
    public class RecordingCapability : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> InvokeCapability { get; set; } = null!;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            InvokeCapability(targetMethod!, args ?? []);
    }
}
