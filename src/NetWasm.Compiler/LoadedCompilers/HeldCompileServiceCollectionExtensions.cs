// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.RemainingTypes;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Validation;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.LoadedCompilers;

internal static class HeldCompileServiceCollectionExtensions
{
    // What a loaded compiler has between two requests: the last compile it read, and the files it still has to write.
    public static IServiceCollection AddHeldCompiles(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<WorkAfterAnswer>();
        services.AddSingleton<HeldCompileSlot>();
        services.AddSingleton<IKeptCompileIdReader, KeptCompileIdReader>();
        services.AddSingleton<IUnusedMemoryReleaser, UnusedMemoryReleaser>();
        services.AddSingleton<IHeldCompileTaker, HeldCompileTaker>();
        services.AddSingleton<IHeldCompileKeeper, HeldCompileKeeper>();
        services.AddSingleton<IEditDropper, EditDropper>();
        return services;
    }

    // A compiler that parses only the assemblies that changed since the last compile. Before the compiler's own services.
    public static IServiceCollection AddHeldAssemblies(this IServiceCollection services, HeldAssemblies last, HeldAssemblies next)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(last);
        ArgumentNullException.ThrowIfNull(next);
        services.AddSingleton<ILastAssemblyFileReader>(new HeldAssemblyFileReader(last));
        services.AddSingleton<ManagedAssemblyLoader>();
        services.AddSingleton<TypeForwarderReader>();
        services.AddSingleton<INotingVariadicCallPlannerFactory, NotingVariadicCallPlannerFactory>();
        services.AddSingleton<IManagedAssemblyLoader>(provider => new HeldAssemblyLoader(
            provider.GetRequiredService<ManagedAssemblyLoader>(),
            provider.GetRequiredService<IManagedAssemblyImageReader>(),
            provider.GetRequiredService<INotingVariadicCallPlannerFactory>(),
            last,
            next));
        services.AddSingleton<ITypeForwarderReader>(provider => new HeldTypeForwarderReader(provider.GetRequiredService<TypeForwarderReader>(), last, next));
        services.AddSingleton<MetadataCompilationMaterializationFactory>();
        services.AddSingleton<IMetadataCompilationMaterializationFactory>(provider => new RemainingTypeMaterializationFactory(new HeldMaterializationFactory(
            provider.GetRequiredService<MetadataCompilationMaterializationFactory>(), new MaterializationRenewer(), last, next)));
        services.AddSingleton<MetadataInvariantValidator>();
        services.AddSingleton<IMetadataInvariantValidator>(provider => new HeldMetadataInvariantValidator(
            provider.GetRequiredService<MetadataInvariantValidator>(), provider.GetRequiredService<ICompilerInvariantExceptionFactory>(), last, next));
        return services;
    }

    // Beside the compiler's own services, which it reads the last compile with.
    public static IServiceCollection AddHeldCompileReader(this IServiceCollection services, HeldCompileSlot slot)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(slot);
        services.AddSingleton<LastPlanDecoder>();
        services.AddSingleton<ILastPlanReader>(provider => new HeldLastPlanReader(slot, provider.GetRequiredService<LastPlanDecoder>()));
        services.AddSingleton<CompilationInputLoader>();
        services.AddSingleton<ICompilationInputLoader>(provider =>
            new HeldInputLoader(slot.Inputs, provider.GetRequiredService<CompilationInputLoader>(), new KeptCompileIdReader()));
        services.AddSingleton<IKeptFunctionIndexReader>(new CarriedFunctionIndexReader(slot, new KeptFunctionIndexReader()));
        return services.AddSingleton<IHeldCompileReader, HeldCompileReader>();
    }
}
