// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.RemainingTypes;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.Loading;

internal static class LoadingServiceCollectionExtensions
{
    public static IServiceCollection AddCompilerLoading(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IManagedAssemblyImageReader, ManagedAssemblyImageReader>();
        services.TryAddSingleton<IManagedAssemblyLoader, ManagedAssemblyLoader>();
        services.TryAddSingleton<ITypeForwarderReader, TypeForwarderReader>();
        services.AddSingleton<INativeParameterFactsReader, NativeParameterFactsReader>();
        services.AddSingleton<INativeImportAttributeReader, NativeImportAttributeReader>();
        services.AddSingleton<INativeImportDeclarationReader, NativeImportDeclarationReader>();
        services.AddSingleton<INativeCallbackDeclarationReader,
            NativeCallbackDeclarationReader>();
        services.AddSingleton<IValueTypeDefinitionStackKindResolver, ValueTypeDefinitionStackKindResolver>();
        services.TryAddSingleton<IMetadataCompilationMaterializationFactory>(static _ =>
            new RemainingTypeMaterializationFactory(new MetadataCompilationMaterializationFactory()));
        services.AddSingleton<IOlderAssemblyReader, OlderAssemblyReader>();
        services.AddSingleton<IRemainingTypeJoiner, RemainingTypeJoiner>();
        services.AddSingleton<ITypeRepositoryFactory, MetadataTypeRepositoryFactory>();
        services.AddSingleton<IFieldRepositoryFactory, MetadataFieldRepositoryFactory>();
        services.AddSingleton<IFieldAttributeDescriptorReaderFactory, FieldAttributeDescriptorReaderFactory>();
        services.AddSingleton<IMethodRepositoryFactory, MetadataMethodRepositoryFactory>();
        services.AddSingleton<ITypeFinderFactory, MetadataTypeFinderFactory>();
        services.AddSingleton<ITypeDefinitionResolverFactory,
            MetadataTypeDefinitionResolverFactory>();
        services.AddSingleton<ITypeIdentityResolverFactory, MetadataTypeIdentityResolverFactory>();
        services.AddSingleton<IMethodInstanceResolverFactory,
            MetadataMethodInstanceResolverFactory>();
        services.AddSingleton<IMetadataEntityBaseTypeResolverFactory,
            MetadataEntityBaseTypeResolverFactory>();
        services.AddSingleton<IMetadataIdentityBaseTypeResolverFactory,
            MetadataIdentityBaseTypeResolverFactory>();
        services.AddSingleton<IBaseTypeIdentityResolverFactory,
            MetadataBaseTypeIdentityResolverFactory>();
        services.AddSingleton<ITypeClassifierFactory, MetadataTypeClassifierFactory>();
        services.AddSingleton<IImplementedInterfaceResolverFactory,
            MetadataImplementedInterfaceResolverFactory>();
        services.AddSingleton<IMethodImplementationResolverFactory,
            MetadataMethodImplementationResolverFactory>();
        services.AddSingleton<IMethodBodyReaderFactory, MetadataMethodBodyReaderFactory>();
        services.AddSingleton<IMethodFinderFactory, MetadataMethodFinderFactory>();
        services.AddSingleton<ISymbolFormatterFactory, MetadataSymbolFormatterFactory>();
        services.AddSingleton<IMetadataCompilationFactory, MetadataCompilationFactory>();
        services.AddSingleton<ILoadedAssemblyNativeStructSourceFactory, LoadedAssemblyNativeStructSourceFactory>();
        services.AddSingleton<IMetadataCompilationLoader, MetadataCompilationLoader>();
        services.AddSingleton<ICallReplacementResolverFactory, CallReplacementResolverFactory>();
        services.AddSingleton<ICallReplacementApplier, CallReplacementApplier>();
        services.AddSingleton<IAssemblyIdentityFormatterFactory,
            AssemblyIdentityFormatterFactory>();
        return services;
    }
}
