// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;

using NetWasm.Compiler.ComponentModel.Optimization;
namespace NetWasm.Compiler.Pipeline;

internal interface IEditedMethodAnalyzer
{
    // Each method definition's own instance analyzed alone, as whole-program analysis
    // analyses it when no analysis crosses methods (O0's defaults), with its sites resolved
    // against the types the program allocates. Generic methods and methods of generic types
    // have no instance of their own and are left unanalyzed.
    EditedMethods Analyze(
        MetadataCompilationSnapshot metadata,
        CompilationPreparation preparation,
        IReadOnlyCollection<EntityKey> definitions,
        IReadOnlyCollection<CliTypeIdentity> allocatedTypes);
}

internal sealed record EditedMethods(
    ImmutableArray<ReachableMethodAnalysis> Methods,
    AnalyzedSites Sites,
    ImmutableArray<EntityKey> Unanalyzed)
{
    // Where every virtual call is dispatched by receiver flow: each edited method's flow fingerprint against the calls
    // planned for it, by name, as the full compile folds it into the method's contribution.
    public ImmutableDictionary<string, Metadata.Inputs.InputFingerprint> FlowFingerprints { get; init; } =
        ImmutableDictionary<string, Metadata.Inputs.InputFingerprint>.Empty;
}

internal sealed class EditedMethodAnalyzer(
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
    ISymbolFormatterFactory symbols) : IEditedMethodAnalyzer
{
    public EditedMethods Analyze(
        MetadataCompilationSnapshot metadata,
        CompilationPreparation preparation,
        IReadOnlyCollection<EntityKey> definitions,
        IReadOnlyCollection<CliTypeIdentity> allocatedTypes)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(definitions);
        var methods = methodRepositories.Create(metadata);
        var instances = methodInstances.Create(metadata);
        var formatter = symbols.Create(metadata);
        var analyzer = analyzers.Create(
            metadata,
            typeRepositories.Create(metadata),
            fieldRepositories.Create(metadata),
            methods,
            typeFinders.Create(metadata),
            typeDefinitions.Create(metadata),
            identities.Create(metadata),
            baseTypeIdentities.Create(metadata),
            implementedInterfaces.Create(metadata),
            bodies.Create(metadata,
                preparation.OptimizationSettings.RuntimeAsyncSuspension == RuntimeAsyncSuspensionPolicy.WholeProgram),
            instances,
            methodImplementations.Create(metadata),
            formatter,
            intrinsics.Create(formatter, metadata.Methods),
            preparation.OptimizationSettings,
            preparation.World,
            preparation.InliningExcludedMethods);
        var analyses = ImmutableArray.CreateBuilder<ReachableMethodAnalysis>(definitions.Count);
        var unanalyzed = ImmutableArray.CreateBuilder<EntityKey>();
        foreach (var key in definitions)
        {
            var definition = methods.GetMethod(key);
            var instance = instances.ResolveMethodInstance(key.Assembly, key.MetadataToken, definition.Name, 0);
            if (instance.IsConstructed || instance.DeclaringType.ContainsGenericParameters ||
                !instance.MethodArguments.IsEmpty || definition.GenericArity != 0)
            {
                unanalyzed.Add(key);
                continue;
            }
            analyses.Add(analyzer.Analyzer.Analyze(new ReachableMethodRequest(instance)));
        }
        var analyzed = analyses.ToImmutable();
        var sites = analyzer.Sites.Plan(analyzed, allocatedTypes);
        if (preparation.OptimizationSettings.ReceiverFlowDispatch != ReceiverFlowDispatchPolicy.EveryVirtualCall)
            return new(analyzed, sites, unanalyzed.ToImmutable());
        bool IsDispatchSite(string key) => sites.DispatchCallSites.ContainsKey(key);
        return new(analyzed, sites, unanalyzed.ToImmutable())
        {
            FlowFingerprints = analyzed.ToImmutableDictionary(
                static method => method.Method.CanonicalName,
                method => analyzer.FlowFingerprints.Fingerprint(method.Body, IsDispatchSite),
                StringComparer.Ordinal),
        };
    }
}
