// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

public sealed class CompilationMetricsIntegrationTests
{
    [Fact]
    public void SingleWorkerCompilationExercisesTheSerialPipeline()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "SingleWorkerCompilation",
            """
            namespace SingleWorkerCompilation;

            public static class EntryPoint
            {
                public static T Identity<T>(T value) => value;
                public static int Run(int value) => Identity(value);
            }
            """);
        var services = new ServiceCollection().AddNetWasmCompiler();
        services.AddSingleton(new CompilerParallelism(1));
        using var provider = services.BuildServiceProvider();
        var options = new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "SingleWorkerCompilation.EntryPoint",
            "Run",
            []);

        var result = provider.GetRequiredService<INetWasmCompiler>()
            .Compile(options);

        Assert.NotEmpty(result.ApplicationModule);
    }

    [Fact]
    public void RealCompilationReportsEveryStageAndReconcilesTotal()
    {
        using var assets = TestAssets.Create();
        var services = new ServiceCollection().AddNetWasmCompiler();
        var progress = new RecordingProgressReporter();
        services.AddSingleton<ICompilerProgressReporter>(progress);
        using var provider = services.BuildServiceProvider();
        var observer = new RecordingObserver();
        var options = CompilerTestSupport.Options(assets, []) with
        {
            MetricsObserver = observer,
        };

        var result = provider.GetRequiredService<INetWasmCompiler>().Compile(options);

        Assert.NotEmpty(result.ApplicationModule);
        var report = Assert.Single(observer.Reports);
        Assert.Equal(CompilerMetricsOutcome.Succeeded, report.Outcome);
        Assert.Null(report.FailedStage);
        // A full compile: the early cutoff runs only when the last compile serves the edit.
        Assert.Equal(
            Enum.GetValues<CompilerMetricStage>().Where(stage =>
                stage is not CompilerMetricStage.FailureReporting and not CompilerMetricStage.EarlyCutoff),
            report.Stages.Select(stage => stage.Stage));
        Assert.Equal(
            report.StageDuration,
            report.Stages.Aggregate(TimeSpan.Zero, (total, stage) => total + stage.Duration));
        Assert.InRange(
            Math.Abs(report.UnattributedDuration.Ticks),
            0,
            TimeSpan.FromMilliseconds(1).Ticks);
        Assert.Equal(report.TotalDuration - report.StageDuration, report.UnattributedDuration);
        Assert.True(report.Stages.Single(stage =>
            stage.Stage == CompilerMetricStage.LoweringAndEmission)
            .Counters["moduleBytes"] > 0);
        Assert.Equal(Enum.GetValues<CompilerProgressStage>().Where(stage => stage != CompilerProgressStage.Failed),
            progress.Stages);
    }

    [Fact]
    public void FailedCompilationReportsCompletedPrefixAndFailureWork()
    {
        using var assets = TestAssets.Create();
        using var provider = new ServiceCollection()
            .AddNetWasmCompiler()
            .BuildServiceProvider();
        var observer = new RecordingObserver();
        var options = CompilerTestSupport.Options(assets, []) with
        {
            EntryTypeName = "Missing.Entry.Type",
            MetricsObserver = observer,
        };

        Assert.ThrowsAny<Exception>(() =>
            provider.GetRequiredService<INetWasmCompiler>().Compile(options));

        var report = Assert.Single(observer.Reports);
        Assert.Equal(CompilerMetricsOutcome.Failed, report.Outcome);
        Assert.Equal("entry", report.FailedStage);
        Assert.Equal(CompilerMetricStage.FailureReporting, report.Stages[^1].Stage);
        Assert.Equal(
            report.StageDuration,
            report.Stages.Aggregate(TimeSpan.Zero, (total, stage) => total + stage.Duration));
        Assert.InRange(
            Math.Abs(report.UnattributedDuration.Ticks),
            0,
            TimeSpan.FromMilliseconds(1).Ticks);
    }

    [Fact]
    public void CanceledCompilationReportsCanceledOutcome()
    {
        using var assets = TestAssets.Create();
        var services = new ServiceCollection().AddNetWasmCompiler();
        services.AddSingleton<IMetadataCompilationLoader>(new CancelingMetadataLoader());
        using var provider = services.BuildServiceProvider();
        var observer = new RecordingObserver();
        var options = CompilerTestSupport.Options(assets, []) with
        {
            MetricsObserver = observer,
        };

        Assert.Throws<OperationCanceledException>(() =>
            provider.GetRequiredService<INetWasmCompiler>().Compile(options));

        var report = Assert.Single(observer.Reports);
        Assert.Equal(CompilerMetricsOutcome.Canceled, report.Outcome);
        Assert.Equal("metadata", report.FailedStage);
        Assert.Equal(CompilerMetricStage.FailureReporting, report.Stages[^1].Stage);
    }

    [Fact]
    public void AnObserverThatFailsASucceededCompilationThrowsItsOwnException()
    {
        using var assets = TestAssets.Create();
        var services = new ServiceCollection().AddNetWasmCompiler();
        var progress = new RecordingProgressReporter();
        services.AddSingleton<ICompilerProgressReporter>(progress);
        using var provider = services.BuildServiceProvider();
        var failure = new InvalidOperationException("observer failure");
        var observer = new RecordingObserver { Exception = failure };
        var options = CompilerTestSupport.Options(assets, []) with
        {
            MetricsObserver = observer,
        };

        Assert.Same(
            failure,
            Assert.Throws<InvalidOperationException>(() =>
                provider.GetRequiredService<INetWasmCompiler>().Compile(options)));

        Assert.Equal(CompilerMetricsOutcome.Succeeded, Assert.Single(observer.Reports).Outcome);
        Assert.DoesNotContain(CompilerProgressStage.Failed, progress.Stages);
    }

    [Fact]
    public void AnObserverThatFailsAFailedCompilationGoesBesideTheCompilationsFailure()
    {
        using var assets = TestAssets.Create();
        using var provider = new ServiceCollection()
            .AddNetWasmCompiler()
            .BuildServiceProvider();
        var failure = new InvalidOperationException("observer failure");
        var observer = new RecordingObserver { Exception = failure };
        var options = CompilerTestSupport.Options(assets, []) with
        {
            EntryTypeName = "Missing.Entry.Type",
            MetricsObserver = observer,
        };

        var thrown = Assert.Throws<AggregateException>(() =>
            provider.GetRequiredService<INetWasmCompiler>().Compile(options));

        Assert.Equal(2, thrown.InnerExceptions.Count);
        Assert.IsAssignableFrom<CompilerException>(thrown.InnerExceptions[0]);
        Assert.Same(failure, thrown.InnerExceptions[1]);
        Assert.Equal(CompilerMetricsOutcome.Failed, Assert.Single(observer.Reports).Outcome);
    }

    private sealed class RecordingObserver : ICompilerMetricsObserver
    {
        public List<CompilerMetricsReport> Reports { get; } = [];

        public Exception? Exception { get; init; }

        public void Report(CompilerMetricsReport report)
        {
            Reports.Add(report);
            if (Exception is not null)
            {
                throw Exception;
            }
        }
    }

    private sealed class RecordingProgressReporter : ICompilerProgressReporter
    {
        public List<CompilerProgressStage> Stages { get; } = [];

        public void Report(CompilerProgressStage stage) => Stages.Add(stage);
    }

    private sealed class CancelingMetadataLoader : IMetadataCompilationLoader
    {
        IMetadataCompilationLease IMetadataCompilationLoader.Load(
            string entryAssemblyPath,
            IEnumerable<string> referencePaths,
            ImmutableDictionary<string, string>? aliases,
            IEnumerable<string>? metadataReferencePaths,
            IEnumerable<string>? originalContractReferencePaths,
            NetWasm.Compiler.Core.NativeInterop.INativeImportBinder? nativeBinding,
            NetWasm.Compiler.Core.NativeInterop.INativeVariadicCallPlanner? nativeVariadics,
            NetWasm.Compiler.Core.JavaScriptImportBinding? javaScriptBinding,
            IDefinitionAssigner? definitions) =>
            throw new OperationCanceledException();
    }
}
