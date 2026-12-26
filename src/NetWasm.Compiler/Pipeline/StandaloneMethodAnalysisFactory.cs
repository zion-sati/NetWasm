// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Pipeline;

internal sealed class StandaloneMethodAnalysisFactory(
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
    ISymbolFormatterFactory symbols) : IStandaloneMethodAnalysisFactory
{
    public StandaloneMethodAnalysis Create(MetadataCompilationSnapshot metadata, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(preparation);
        var formatter = symbols.Create(metadata);
        return analyzers.Create(
            metadata,
            typeRepositories.Create(metadata),
            fieldRepositories.Create(metadata),
            methodRepositories.Create(metadata),
            typeFinders.Create(metadata),
            typeDefinitions.Create(metadata),
            identities.Create(metadata),
            baseTypeIdentities.Create(metadata),
            implementedInterfaces.Create(metadata),
            bodies.Create(metadata, preparation.OptimizationSettings.RuntimeAsyncLowering()),
            methodInstances.Create(metadata),
            methodImplementations.Create(metadata),
            formatter,
            intrinsics.Create(formatter, metadata.Methods, preparation.OptimizationSettings.RelaxedSimd),
            preparation.OptimizationSettings,
            preparation.World,
            preparation.CollectorHasGenerations,
            preparation.InliningExcludedMethods);
    }
}
