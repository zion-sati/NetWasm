// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Generations;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Validation;

namespace NetWasm.Compiler.Pipeline;

internal sealed class CompilationAnalysisBuilder(
    IWholeProgramAnalyzerFactory analyzers,
    IRuntimeIntrinsicRegistryFactory intrinsics,
    IReachabilityInvariantValidator reachabilityInvariants,
    IComponentReachabilityValidator componentReachability,
    IPlainCoreModuleValidator plainCoreModules,
    ITypeRepositoryFactory typeRepositories,
    IFieldRepositoryFactory fieldRepositories,
    IMethodRepositoryFactory methodRepositories,
    ITypeClassifierFactory classifiers,
    ITypeFinderFactory typeFinders,
    ITypeDefinitionResolverFactory typeDefinitions,
    ITypeIdentityResolverFactory identities,
    IBaseTypeIdentityResolverFactory baseTypeIdentities,
    IImplementedInterfaceResolverFactory implementedInterfaces,
    IMethodBodyReaderFactory bodies,
    IMethodInstanceResolverFactory methodInstances,
    IMethodImplementationResolverFactory methodImplementations,
    ISymbolFormatterFactory symbols,
    IJavaScriptAsyncBindingResolverFactory asyncBindings,
    IReceiverProverFactory receivers,
    IUnlinkedNativeImportReporter unlinkedNativeImports,
    IMissingMemberReporter missingMembers,
    IUnplannedAttributeQueryReporter unplannedAttributeQueries,
    IGenericRecursionReporter genericRecursion,
    IMissingMemberBodyReaderFactory missingMemberBodies,
    IYoungConstructorProverFactory youngConstructors,
    ICompilerReceiverFlowReportWriter receiverFlowReports,
    IJsonEnumMemberNameValidator jsonEnumMemberNames,
    IFieldAttributeDescriptorReaderFactory fieldAttributes,
    Splitting.IStubbingMethodBodyReaderFactory stubbingBodies,
    IProgramFactRecorderFactory programFacts) : ICompilationAnalysisBuilder
{
    private readonly ICompilerReceiverFlowReportWriter _receiverFlowReports =
        receiverFlowReports ?? throw new ArgumentNullException(nameof(receiverFlowReports));
    private readonly IJsonEnumMemberNameValidator _jsonEnumMemberNames =
        jsonEnumMemberNames ?? throw new ArgumentNullException(nameof(jsonEnumMemberNames));
    private readonly IFieldAttributeDescriptorReaderFactory _fieldAttributes =
        fieldAttributes ?? throw new ArgumentNullException(nameof(fieldAttributes));
    private readonly IWholeProgramAnalyzerFactory _analyzers = analyzers ??
        throw new ArgumentNullException(nameof(analyzers));
    private readonly IRuntimeIntrinsicRegistryFactory _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));
    private readonly IReachabilityInvariantValidator _reachabilityInvariants =
        reachabilityInvariants ?? throw new ArgumentNullException(nameof(reachabilityInvariants));
    private readonly IComponentReachabilityValidator _componentReachability =
        componentReachability ?? throw new ArgumentNullException(nameof(componentReachability));
    private readonly IPlainCoreModuleValidator _plainCoreModules =
        plainCoreModules ?? throw new ArgumentNullException(nameof(plainCoreModules));
    private readonly ITypeRepositoryFactory _typeRepositories = typeRepositories ??
        throw new ArgumentNullException(nameof(typeRepositories));
    private readonly IFieldRepositoryFactory _fieldRepositories = fieldRepositories ??
        throw new ArgumentNullException(nameof(fieldRepositories));
    private readonly IMethodRepositoryFactory _methodRepositories = methodRepositories ??
        throw new ArgumentNullException(nameof(methodRepositories));
    private readonly ITypeClassifierFactory _classifiers = classifiers ??
        throw new ArgumentNullException(nameof(classifiers));
    private readonly ITypeFinderFactory _typeFinders = typeFinders ??
        throw new ArgumentNullException(nameof(typeFinders));
    private readonly ITypeDefinitionResolverFactory _typeDefinitions = typeDefinitions ??
        throw new ArgumentNullException(nameof(typeDefinitions));
    private readonly ITypeIdentityResolverFactory _identities = identities ??
        throw new ArgumentNullException(nameof(identities));
    private readonly IBaseTypeIdentityResolverFactory _baseTypeIdentities = baseTypeIdentities ??
        throw new ArgumentNullException(nameof(baseTypeIdentities));
    private readonly IImplementedInterfaceResolverFactory _implementedInterfaces =
        implementedInterfaces ?? throw new ArgumentNullException(nameof(implementedInterfaces));
    private readonly IMethodBodyReaderFactory _bodies = bodies ??
        throw new ArgumentNullException(nameof(bodies));
    private readonly IMethodInstanceResolverFactory _methodInstances = methodInstances ??
        throw new ArgumentNullException(nameof(methodInstances));
    private readonly IMethodImplementationResolverFactory _methodImplementations =
        methodImplementations ?? throw new ArgumentNullException(nameof(methodImplementations));
    private readonly ISymbolFormatterFactory _symbols = symbols ??
        throw new ArgumentNullException(nameof(symbols));
    private readonly IJavaScriptAsyncBindingResolverFactory _asyncBindings = asyncBindings ??
        throw new ArgumentNullException(nameof(asyncBindings));
    private readonly IReceiverProverFactory _receivers = receivers ??
        throw new ArgumentNullException(nameof(receivers));
    private readonly IYoungConstructorProverFactory _youngConstructors = youngConstructors ??
        throw new ArgumentNullException(nameof(youngConstructors));
    private readonly IUnlinkedNativeImportReporter _unlinkedNativeImports = unlinkedNativeImports ??
        throw new ArgumentNullException(nameof(unlinkedNativeImports));
    private readonly IMissingMemberReporter _missingMembers = missingMembers ??
        throw new ArgumentNullException(nameof(missingMembers));
    private readonly IUnplannedAttributeQueryReporter _unplannedAttributeQueries = unplannedAttributeQueries ??
        throw new ArgumentNullException(nameof(unplannedAttributeQueries));
    private readonly IGenericRecursionReporter _genericRecursion = genericRecursion ??
        throw new ArgumentNullException(nameof(genericRecursion));
    private readonly IMissingMemberBodyReaderFactory _missingMemberBodies = missingMemberBodies ??
        throw new ArgumentNullException(nameof(missingMemberBodies));
    private readonly Splitting.IStubbingMethodBodyReaderFactory _stubbingBodies = stubbingBodies ??
        throw new ArgumentNullException(nameof(stubbingBodies));
    private readonly IProgramFactRecorderFactory _programFacts = programFacts ??
        throw new ArgumentNullException(nameof(programFacts));

    public CompilationAnalysis Analyze(
        MetadataCompilationSnapshot metadata,
        CompilationPreparation preparation,
        Splitting.CodeSplittingStubs? stubs = null)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(preparation);

        var types = _typeRepositories.Create(metadata);
        var fields = _fieldRepositories.Create(metadata);
        var methods = _methodRepositories.Create(metadata);
        var typeClassifier = _classifiers.Create(metadata);
        var typeFinder = _typeFinders.Create(metadata);
        var typeDefinitions = _typeDefinitions.Create(metadata);
        var identities = _identities.Create(metadata);
        var baseTypeIdentities = _baseTypeIdentities.Create(metadata);
        var implementedInterfaces = _implementedInterfaces.Create(metadata);
        var bodies = _missingMemberBodies.Create(_bodies.Create(metadata,
            preparation.OptimizationSettings.RuntimeAsyncSuspension == RuntimeAsyncSuspensionPolicy.WholeProgram),
            preparation.MissingApiAsError);
        // Code splitting's partition analyses: the program as it runs before a piece loads, with the bodies that only
        // the piece runs replaced by a throw (CodeSplittingPartitioner).
        bodies = _stubbingBodies.Create(bodies, stubs);
        var methodInstances = _methodInstances.Create(metadata);
        var methodImplementations = _methodImplementations.Create(metadata);
        var symbols = _symbols.Create(metadata);
        var world = preparation.World;
        var asyncBindingResolver = _asyncBindings.Create(
            typeFinder,
            typeDefinitions,
            identities,
            fields,
            methods,
            methodInstances,
            symbols);

        var runtimeIntrinsics = _intrinsics.Create(symbols, metadata.Methods);
        // The answers the fact reducers give, which a partition analysis is held to (IProgramFactRecorder).
        var facts = _programFacts.Create(stubs?.HeldFacts);
        var program = _analyzers.Create(
            metadata,
            types,
            fields,
            methods,
            typeFinder,
            typeDefinitions,
            identities,
            baseTypeIdentities,
            implementedInterfaces,
            bodies,
            methodInstances,
            methodImplementations,
            symbols,
            asyncBindingResolver.Resolve,
            runtimeIntrinsics,
            preparation.OptimizationSettings,
            world,
            preparation.InliningExcludedMethods,
            preparation.ReportsReceiverFlow,
            preparation.ReceiverFlowAuditFailure,
            preparation.VerifiesRoundReuse,
            preparation.ClosureOrderSeed,
            facts).Analyze(
            preparation.Entry.EntryPoint,
            preparation.Exports,
            preparation.ReachabilityRoots);
        program = program with { Facts = facts.Answers };
        // A partition analysis only says what is reached; the compile's own analysis reports and validates the program.
        if (stubs is not null)
            return new CompilationAnalysis(program);
        // Written before the program is validated, so a compile that fails validation (NW1009 for an import the
        // world lacks) still leaves the report that shows how its calls were bound.
        if (preparation.Options is { } options)
        {
            _receiverFlowReports.Write(options, program.ReceiverFlow);
        }
        _reachabilityInvariants.Validate(
            methodInstances,
            typeClassifier,
            program,
            runtimeIntrinsics);
        // A plain core module's own rules first: a WASI import it reaches is not the world's.
        _plainCoreModules.Validate(program, preparation.Exports, world, methods, symbols);
        _componentReachability.Validate(
            program,
            preparation.Exports,
            preparation.ComponentContract,
            methods,
            symbols);
        _jsonEnumMemberNames.Validate(program, typeDefinitions, fields,
            _fieldAttributes.Create(metadata, typeDefinitions, identities));
        _unlinkedNativeImports.Report(program, symbols);
        _missingMembers.Report(program);
        _unplannedAttributeQueries.Report(program);
        _genericRecursion.Report(program);
        // Whether a method's this can be null depends on every call of it, so its
        // proof waits for the whole program.
        var proven = _receivers.Create(types, fields, methods, methodInstances, symbols,
            preparation.OptimizationSettings.NewObjectNullCheckElimination ==
            NewObjectNullCheckEliminationPolicy.ConstructedObjects).Prove(program);
        // Whether a constructor's this is young depends on every way the program reaches it; only a collector with
        // generations, which records stores into old objects, reads it.
        if (preparation.CollectorHasGenerations)
            proven = _youngConstructors.Create(types, fields, methods, methodInstances, symbols).Prove(proven);
        return new CompilationAnalysis(proven);
    }
}
