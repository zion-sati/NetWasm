// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Pipeline;

internal sealed class EditedMethodAnalyzerFactory(
    IStandaloneMethodAnalyzerFactory analyzers,
    IRuntimeIntrinsicRegistryFactory intrinsics,
    ITypeRepositoryFactory typeRepositories,
    IFieldRepositoryFactory fieldRepositories,
    IMethodRepositoryFactory methodRepositories,
    ITypeFinderFactory typeFinders,
    ITypeDefinitionResolverFactory typeDefinitions,
    ITypeIdentityResolverFactory identities,
    IBaseTypeIdentityResolverFactory baseTypeIdentities,
    IImplementedInterfaceResolverFactory implementedInterfaces,
    IMethodBodyReaderFactory bodies,
    IMethodInstanceResolverFactory methodInstances,
    IMethodImplementationResolverFactory methodImplementations,
    ISymbolFormatterFactory symbols) : IEditedMethodAnalyzerFactory
{
    public IEditedMethodAnalyzer Create(MetadataCompilationSnapshot metadata, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(preparation);
        var methods = methodRepositories.Create(metadata);
        var instances = methodInstances.Create(metadata);
        var formatter = symbols.Create(metadata);
        return new EditedMethodAnalyzer(analyzers.Create(
            metadata,
            typeRepositories.Create(metadata),
            fieldRepositories.Create(metadata),
            methods,
            typeFinders.Create(metadata),
            typeDefinitions.Create(metadata),
            identities.Create(metadata),
            baseTypeIdentities.Create(metadata),
            implementedInterfaces.Create(metadata),
            bodies.Create(metadata, preparation.OptimizationSettings.RuntimeAsyncLowering()),
            instances,
            methodImplementations.Create(metadata),
            formatter,
            intrinsics.Create(formatter, metadata.Methods, preparation.OptimizationSettings.RelaxedSimd),
            preparation.OptimizationSettings,
            preparation.World,
            preparation.CollectorHasGenerations,
            preparation.InliningExcludedMethods), methods, instances);
    }
}
