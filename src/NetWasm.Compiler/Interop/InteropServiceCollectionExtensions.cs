// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.JavaScriptInterop;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.Interop;

internal static class InteropServiceCollectionExtensions
{
    public static IServiceCollection AddCompilerInterop(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(JavaScriptSignatureValidatorFactory.CreateImports());
        services.AddSingleton(JavaScriptSignatureValidatorFactory.CreateExports());
        services.AddSingleton<IInteropDeclarationValidator,
            InteropDeclarationValidator>();
        services.AddSingleton<IJSHostModuleImportFinder,
            JSHostModuleImportFinder>();
        services.TryAddSingleton<IJavaScriptImportNamer, JavaScriptImportNamer>();
        services.TryAddSingleton<IJavaScriptImportLinkNamer, JavaScriptImportLinkNamer>();
        services.TryAddSingleton<IHostCallbackExportNamer, HostCallbackExportNamer>();
        services.AddSingleton<IHostImportModuleValidator>(static _ => new ApplicationImportModuleValidator(new NamedImportModuleValidator()));
        services.AddSingleton<IHostInteropManifestBuilder,
            HostInteropManifestBuilder>();
        services.AddSingleton<IComponentContractResolver,
            ComponentContractResolver>();
        services.AddSingleton<IAsyncComponentExportResolver,
            AsyncComponentExportResolver>();
        services.AddSingleton<IWitManagedBindingSelector,
            WitManagedBindingSelector>();
        services.AddSingleton<IJavaScriptAsyncBindingResolverFactory,
            JavaScriptAsyncBindingResolverFactory>();
        return services;
    }
}
