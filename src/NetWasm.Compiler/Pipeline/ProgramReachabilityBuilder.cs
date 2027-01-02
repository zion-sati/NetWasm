// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.Analysis.Generations;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.Analysis.ReturnedArguments;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Validation;

namespace NetWasm.Compiler.Pipeline;

internal interface IProgramReachabilityBuilder
{
    // What the program reaches, from the given bodies where there are any (none for the compile itself), and the
    // per-compile services the analysis read it through.
    ProgramReachability Reach(
        MetadataCompilationSnapshot metadata,
        CompilationPreparation preparation,
        ImmutableDictionary<string, CilMethodBody>? startingBodies);
}

/// <summary>
/// The reached program and the per-compile services its analysis read it through, which the reports, validators and
/// proofs that follow (<see cref="CompilationAnalysisBuilder"/>) read it through too.
/// </summary>
internal sealed class ProgramReachability(
    ReachableProgram program,
    ITypeRepository types,
    IFieldRepository fields,
    IMethodRepository methods,
    ITypeClassifier typeClassifier,
    ITypeDefinitionResolver typeDefinitions,
    ITypeIdentityResolver identities,
    IMethodInstanceResolver methodInstances,
    ISymbolFormatter symbols,
    IRuntimeIntrinsicRegistry runtimeIntrinsics)
{
    public ReachableProgram Program { get; } = program;
    public ITypeRepository Types { get; } = types;
    public IFieldRepository Fields { get; } = fields;
    public IMethodRepository Methods { get; } = methods;
    public ITypeClassifier TypeClassifier { get; } = typeClassifier;
    public ITypeDefinitionResolver TypeDefinitions { get; } = typeDefinitions;
    public ITypeIdentityResolver Identities { get; } = identities;
    public IMethodInstanceResolver MethodInstances { get; } = methodInstances;
    public ISymbolFormatter Symbols { get; } = symbols;
    public IRuntimeIntrinsicRegistry RuntimeIntrinsics { get; } = runtimeIntrinsics;
}

/// <summary>
/// Runs the whole-program analysis. The compile reads its result through <see cref="CompilationAnalysisBuilder"/>, which
/// reports on and validates it; code splitting reads only what runs before each piece loads.
/// A program it cannot settle is analyzed again as <see cref="IRepeatedAnalysisPlanner"/> says.
/// </summary>
internal sealed class ProgramReachabilityBuilder(
    IWholeProgramAnalyzerFactory analyzers,
    IRuntimeIntrinsicRegistryFactory intrinsics,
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
    IMissingMemberBodyReaderFactory missingMemberBodies,
    IReturnedArgumentBodyReaderFactory returnedArgumentBodies,
    IRepeatedAnalysisPlanner repeats,
    IAnalysisStepRecorder steps) : IProgramReachabilityBuilder
{
    private readonly IWholeProgramAnalyzerFactory _analyzers = analyzers ??
        throw new ArgumentNullException(nameof(analyzers));
    private readonly IRuntimeIntrinsicRegistryFactory _intrinsics = intrinsics ??
        throw new ArgumentNullException(nameof(intrinsics));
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
    private readonly IMissingMemberBodyReaderFactory _missingMemberBodies = missingMemberBodies ??
        throw new ArgumentNullException(nameof(missingMemberBodies));
    private readonly IReturnedArgumentBodyReaderFactory _returnedArgumentBodies = returnedArgumentBodies ??
        throw new ArgumentNullException(nameof(returnedArgumentBodies));
    private readonly IRepeatedAnalysisPlanner _repeats = repeats ?? throw new ArgumentNullException(nameof(repeats));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public ProgramReachability Reach(
        MetadataCompilationSnapshot metadata,
        CompilationPreparation preparation,
        ImmutableDictionary<string, CilMethodBody>? startingBodies)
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
        var bodies = _returnedArgumentBodies.Create(_missingMemberBodies.Create(_bodies.Create(metadata,
            preparation.OptimizationSettings.RuntimeAsyncLowering()),
            preparation.MissingApiAsError), typeFinder, methods, fields);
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

        var runtimeIntrinsics = _intrinsics.Create(symbols, metadata.Methods, preparation.OptimizationSettings.RelaxedSimd);
        ReachableProgram Analyze(AnalysisAttempt attempt) => _analyzers.Create(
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
            attempt.Settings,
            world,
            preparation.InliningExcludedMethods,
            preparation.ReportsReceiverFlow,
            preparation.ReceiverFlowAuditFailure,
            preparation.VerifiesRoundReuse,
            preparation.ClosureOrderSeed,
            preparation.AuditsValueSets).Analyze(
            preparation.Entry.EntryPoint,
            preparation.Exports,
            attempt.MadeTypes.IsEmpty ? preparation.ReachabilityRoots : preparation.ReachabilityRoots with
            {
                RuntimeTypes = [.. preparation.ReachabilityRoots.RuntimeTypes, .. attempt.MadeTypes],
            },
            startingBodies);
        var program = Settled(Analyze, preparation);
        return new ProgramReachability(program, types, fields, methods, typeClassifier, typeDefinitions, identities,
            methodInstances, symbols, runtimeIntrinsics);
    }

    private ReachableProgram Settled(Func<AnalysisAttempt, ReachableProgram> analyze, CompilationPreparation preparation)
    {
        var attempt = new AnalysisAttempt(preparation.OptimizationSettings, []);
        Func<ReachableProgram> run = () => analyze(attempt);
        while (true)
        {
            try
            {
                return run();
            }
            catch (UnsettledProgramException unsettled)
            {
                if (_repeats.Plan(attempt, unsettled, preparation.VerifiesRoundReuse) is not { } repeated)
                    throw new CompilerException(unsettled.Diagnostic, unsettled);
                attempt = repeated.Attempt;
                run = () => _steps.Record(repeated.Step, () => analyze(repeated.Attempt));
            }
        }
    }
}
