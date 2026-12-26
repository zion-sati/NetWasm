// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Worlds;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.ComponentModel.Packaging;

internal static class PackagingServiceCollectionExtensions
{
    public static IServiceCollection AddCompilerComponentModelPackaging(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IComponentManifestBuilder, ComponentManifestBuilder>();
        services.AddSingleton<IComponentPackageOperationRunner,
            ComponentPackageOperationRunner>();
        services.AddSingleton<IComponentPackageInputValidator,
            ComponentPackageInputValidator>();
        services.AddSingleton<IComponentPackageWorkspaceFactory,
            ComponentPackageWorkspaceFactory>();
        services.AddSingleton<IComponentPackageExecution,
            ComponentPackageExecution>();
        services.AddSingleton<IPlainCoreModuleImportValidator, PlainCoreModuleImportValidator>();
        services.AddSingleton<IWasmModuleImportReader, WasmModuleImportReader>();
        services.AddSingleton<IComponentImportModuleValidator, ComponentImportModuleValidator>();
        services.AddSingleton<ICommandExportValidator, CommandExportValidator>();
        services.AddSingleton<IComponentPackagingCapability,
            ComponentPackagingCapability>();
        services.AddSingleton<IComponentPackager, ComponentPackager>();
        services.AddSingleton<IWitWorldSpecifierFormatter,
            WitWorldSpecifierFormatter>();
        services.AddSingleton<IWitWorldSelector, WitWorldSelector>();
        services.AddSingleton<IComponentBuilder, ComponentBuilder>();
        return services;
    }
}
