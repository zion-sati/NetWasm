// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Assemblies.Methods;
using NetWasm.Compiler.Pipeline.Barebones.Exceptions;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.Pipeline.Barebones;

// What compiles a barebones program differently from any other, each behavior a class of its own.
internal static class BarebonesPipelineServices
{
    // The pipeline of these services with their barebones replacements. The services given stay as they are.
    public static ComposedPipeline ComposeBarebonesPipeline(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        IServiceCollection barebones = new ServiceCollection();
        foreach (var service in services) barebones.Add(service);
        var provider = barebones.UseBarebonesPipeline().BuildServiceProvider();
        return new(provider.GetRequiredService<ICompilationPipelineExecutor>(), provider);
    }

    public static IServiceCollection UseBarebonesPipeline(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.Replace(ServiceDescriptor.Singleton<ICompilationPipelineExecutor>(static provider =>
            PipelineServiceCollectionExtensions.CreateExecutor(
                provider.GetRequiredService<CompilationPipelineExecutor>(), provider.GetRequiredService<IStaticImageReader>())));
        services.Replace(ServiceDescriptor.Singleton<IPlatformWorldNarrower, UnhostedWorldNarrower>());
        services.Replace(ServiceDescriptor.Singleton<IManagedStaticDataBuilderFactory, BarebonesStaticDataBuilderFactory>());
        services.Replace(ServiceDescriptor.Singleton<ICompilationRootMapBuilder, BarebonesRootMapBuilder>());
        services.Replace(ServiceDescriptor.Singleton<IEmittedModuleFinisher, BarebonesModuleFinisher>());
        services.Replace(ServiceDescriptor.Singleton<IHostImportModuleValidator, NamedImportModuleValidator>());
        services.AddSingleton<NativeImportBinderFactory>();
        services.Replace(ServiceDescriptor.Singleton<INativeImportBinderFactory>(static provider =>
            new EveryNativeImportBinderFactory(provider.GetRequiredService<NativeImportBinderFactory>())));
        services.AddSingleton<WasmOptimizationSettingsResolver>();
        services.Replace(ServiceDescriptor.Singleton<IWasmOptimizationSettingsResolver>(static provider =>
            new BarebonesOptimizationSettingsResolver(provider.GetRequiredService<WasmOptimizationSettingsResolver>())));
        services.AddSingleton<RuntimeIntrinsicRegistryFactory>();
        services.Replace(ServiceDescriptor.Singleton<IRuntimeIntrinsicRegistryFactory>(static provider =>
            new LibraryHeapIntrinsicRegistryFactory(provider.GetRequiredService<RuntimeIntrinsicRegistryFactory>())));
        services.Replace(ServiceDescriptor.Singleton<INonThrowingInstructionClassifier, OnlyCallsThrow>());
        services.AddSingleton<MetadataMethodBodyReaderFactory>();
        services.Replace(ServiceDescriptor.Singleton<IMethodBodyReaderFactory>(static provider =>
            new BarebonesBodyReaderFactory(provider.GetRequiredService<MetadataMethodBodyReaderFactory>(),
                provider.GetRequiredService<ITypeFinderFactory>(), provider.GetRequiredService<IMethodRepositoryFactory>(),
                provider.GetRequiredService<IMethodInstanceResolverFactory>())));
        services.AddSingleton<EmissionPolicySelector>();
        services.Replace(ServiceDescriptor.Singleton<IEmissionPolicySelector>(static provider =>
            new BarebonesEmissionPolicySelector(provider.GetRequiredService<EmissionPolicySelector>())));
        services.AddSingleton<ProgramAnalysisStage>();
        services.Replace(ServiceDescriptor.Singleton<IProgramAnalysisStage>(static provider =>
            new BarebonesProgramAnalysisStage(provider.GetRequiredService<IBarebonesProgramChecker>(),
                provider.GetRequiredService<IHidingDeleteReporter>(), provider.GetRequiredService<ProgramAnalysisStage>())));
        services.AddSingleton<IOptionalArgumentReader, OptionalArgumentReader>();
        services.AddSingleton<IHidingDeleteReporter, HidingDeleteReporter>();
        services.AddSingleton<IBarebonesConstructReader, AllocationConstructReader>();
        services.AddSingleton<IBarebonesConstructReader, RuntimeConstructReader>();
        services.AddSingleton<IBarebonesConstructReader, VectorElementConstructReader>();
        services.AddSingleton<IBarebonesEntryPointValidator, BarebonesEntryPointValidator>();
        services.AddSingleton<IBarebonesModuleOptimizer, BarebonesModuleOptimizer>();
        services.AddSingleton<INativeLibraryFunctionValidator, NativeLibraryFunctionValidator>();
        services.AddSingleton<IAllocatorSelector, AllocatorSelector>();
        services.AddSingleton<IBarebonesLibraryLinker, BarebonesLibraryLinker>();
        services.AddSingleton<INewObjectDescriber, NewObjectDescriber>();
        services.AddSingleton<IBoxDescriber, BoxDescriber>();
        services.AddSingleton<ILibrarySiteAttributor, LibrarySiteAttributor>();
        services.AddSingleton<IBarebonesSiteFinder, BarebonesSiteFinder>();
        services.AddSingleton<IBarebonesSiteFormatter, BarebonesSiteFormatter>();
        services.AddSingleton<IBarebonesProgramChecker, BarebonesProgramChecker>();
        return services;
    }
}
