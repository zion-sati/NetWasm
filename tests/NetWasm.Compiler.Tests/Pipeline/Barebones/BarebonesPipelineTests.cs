// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesPipelineTests
{
    [Fact]
    public void ABarebonesProgramsServicesReplaceTheOrdinaryOnes()
    {
        var collection = new ServiceCollection();
        collection.AddNetWasmCompiler();
        using var services = collection.UseBarebonesPipeline().BuildServiceProvider();

        Assert.IsType<FunctionSlottingExecutor>(services.GetRequiredService<ICompilationPipelineExecutor>());
        Assert.IsType<UnhostedWorldNarrower>(services.GetRequiredService<IPlatformWorldNarrower>());
        Assert.IsType<BarebonesRootMapBuilder>(services.GetRequiredService<ICompilationRootMapBuilder>());
        Assert.IsType<BarebonesStaticDataBuilderFactory>(services.GetRequiredService<IManagedStaticDataBuilderFactory>());
        Assert.IsType<BarebonesModuleFinisher>(services.GetRequiredService<IEmittedModuleFinisher>());
        Assert.IsType<NamedImportModuleValidator>(services.GetRequiredService<IHostImportModuleValidator>());
        Assert.IsType<EveryNativeImportBinderFactory>(services.GetRequiredService<INativeImportBinderFactory>());
        Assert.IsType<BarebonesOptimizationSettingsResolver>(services.GetRequiredService<IWasmOptimizationSettingsResolver>());
        Assert.IsType<BarebonesEmissionPolicySelector>(services.GetRequiredService<IEmissionPolicySelector>());
        Assert.IsType<BarebonesProgramAnalysisStage>(services.GetRequiredService<IProgramAnalysisStage>());
        Assert.Equal(3, services.GetServices<IBarebonesConstructReader>().Count());
    }

    // No other program pays for them.
    [Fact]
    public void AnOrdinaryCompilersServicesHaveNoBarebonesPart()
    {
        var collection = new ServiceCollection();
        collection.AddNetWasmCompiler();
        using var services = collection.BuildServiceProvider();

        Assert.Null(services.GetService<IBarebonesProgramChecker>());
        Assert.IsType<CompilationRootMapBuilder>(services.GetRequiredService<ICompilationRootMapBuilder>());
        Assert.IsType<ManagedStaticDataBuilderFactory>(services.GetRequiredService<IManagedStaticDataBuilderFactory>());
        Assert.IsType<LinkedLaterModuleFinisher>(services.GetRequiredService<IEmittedModuleFinisher>());
        Assert.IsType<PlainCoreModuleWorldNarrower>(services.GetRequiredService<IPlatformWorldNarrower>());
        Assert.IsType<ApplicationImportModuleValidator>(services.GetRequiredService<IHostImportModuleValidator>());
    }

    [Fact]
    public void TheServicesAreMadeAtTheFirstProgramAndLeftWithThePipeline()
    {
        var collection = new ServiceCollection();
        var made = 0;
        var metrics = new Metrics();
        collection.AddNetWasmCompiler();
        collection.AddSingleton<ICompilationMetricsRequestFactory>(_ =>
        {
            made++;
            return metrics;
        });
        var pipeline = new BarebonesPipeline(collection);
        var options = EmissionFixtures.Options with { MetricsObserver = new Observer() };

        Assert.Equal(0, made);
        Assert.Equal("made", Assert.Throws<InvalidOperationException>(() => pipeline.Execute(options)).Message);
        Assert.Throws<InvalidOperationException>(() => pipeline.Execute(options));
        Assert.Equal(1, made);
        Assert.False(metrics.Disposed);
        pipeline.Dispose();
        Assert.True(metrics.Disposed);
        // The collection it was given is still the ordinary compiler's.
        Assert.DoesNotContain(collection, static service => service.ServiceType == typeof(IBarebonesProgramChecker));
    }

    [Fact]
    public void AnUnusedPipelineMakesNothing()
    {
        new BarebonesPipeline(new ServiceCollection()).Dispose();

        Assert.Throws<ArgumentNullException>("services", () => new BarebonesPipeline(null!));
        using var unused = new BarebonesPipeline(new ServiceCollection());
        Assert.Throws<ArgumentNullException>("options", () => unused.Execute(null!));
        Assert.Throws<ArgumentNullException>("services", () => BarebonesPipelineServices.ComposeBarebonesPipeline(null!));
        Assert.Throws<ArgumentNullException>("services", () => BarebonesPipelineServices.UseBarebonesPipeline(null!));
        using var services = new ServiceCollection().BuildServiceProvider();
        Assert.Throws<ArgumentNullException>("executor", () => new ComposedPipeline(null!, services));
        Assert.Throws<ArgumentNullException>("services", () => new ComposedPipeline(new UnusedExecutor(), null!));
    }

    // Stops a compile as it starts, which tells whose services ran it.
    private sealed class Metrics : ICompilationMetricsRequestFactory, IDisposable
    {
        public bool Disposed { get; private set; }

        public CompilationMetricsRequest Create(ICompilerMetricsObserver observer) => throw new InvalidOperationException("made");

        public void Dispose() => Disposed = true;
    }

    private sealed class UnusedExecutor : ICompilationPipelineExecutor
    {
        public CompilationOutcome Execute(CompilerOptions options, bool serveFromLastCompile = false) => throw new NotSupportedException();
    }

    private sealed class Observer : ICompilerMetricsObserver
    {
        public void Report(CompilerMetricsReport report)
        {
        }
    }
}
