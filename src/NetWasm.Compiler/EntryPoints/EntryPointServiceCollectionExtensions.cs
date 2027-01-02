// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.Assemblies.Attributes;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.TypeNames;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.EntryPoints;

internal static class EntryPointServiceCollectionExtensions
{
    public static IServiceCollection AddCompilerEntryPoints(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IEntryPointValidationStrategy,
            RawFunctionEntryPointValidationStrategy>();
        services.AddSingleton<IEntryPointValidationStrategy,
            ManagedExecutableEntryPointValidationStrategy>();
        services.AddSingleton<IEntryPointValidator, EntryPointValidator>();
        services.AddSingleton<IEntryPointSelector, EntryPointSelector>();
        services.AddSingleton<ICompilationExportResolver, RequestedExportResolver>();
        services.AddSingleton<ICompilationExportResolver, JavaScriptExportResolver>();
        services.AddSingleton<ICompilationExportResolver, WitExportResolver>();
        services.AddSingleton<ICompilationExportResolver,
            WitPostReturnExportResolver>();
        services.AddSingleton<ICompilationExportResolver, HostEventLoopExportResolver>();
        services.AddSingleton<IUnusedEventLoopRemover, UnusedEventLoopRemover>();
        services.AddSingleton<IMetadataUpdateHandlerFinder>(static _ => new MetadataUpdateHandlerFinder(new AttributeTypeNameReader(new TypeDefinitionNameReader())));
        services.AddSingleton<ICompilationExportResolver, UpdateNotificationExportResolver>();
        services.AddSingleton<ICompilationExportNameValidator,
            CompilationExportNameValidator>();
        services.AddSingleton<ICompilationExportsResolver, CompilationExportResolver>();
        services.AddSingleton<ICompilationEntryResolver, CompilationEntryResolver>();
        services.AddSingleton<IArgumentReadDetector, ArgumentReadDetector>();
        services.AddSingleton<IManagedExecutableArgumentFactoryResolver,
            ManagedExecutableArgumentFactoryResolver>();
        services.AddSingleton<IManagedExecutableExitResolver, ManagedExecutableExitResolver>();
        return services;
    }
}
