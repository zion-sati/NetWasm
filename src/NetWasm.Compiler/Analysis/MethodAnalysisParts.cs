// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

/// <summary>The factories a compile's per-method analysis is built from.</summary>
internal sealed class MethodAnalysisFactories(
    ICalledMethodResolverFactory calledMethods,
    ITypeOperandResolverFactory typeOperands,
    IMethodSpecializerFactory specializers,
    IManagedMethodOptimizerFactory optimizers,
    IAttributeQueryMethodSpecializerFactory attributeQueries,
    IDispatchTargetResolverFactory dispatchTargets,
    ITypeRelationshipClassifierFactory typeRelationships,
    ITypeRelationshipKeyResolverFactory typeRelationshipKeys,
    IDelegateTypeRecognizerFactory delegateTypes,
    IReachabilityInstructionAnalyzerFactory instructionAnalyzers,
    IReachableMethodAnalyzerFactory methodAnalyzers,
    IImplicitExceptionDiscoveryFactory exceptionDiscoveries,
    IBaseTypeResolverFactory baseTypeResolvers,
    IDelegateMethodClassifierFactory delegateMethodClassifiers,
    IDispatchSiteKeyBuilder dispatchSiteKeys,
    IControlFlowGraphBuilderFactory graphBuilders)
{
    public ICalledMethodResolverFactory CalledMethods { get; } = calledMethods;
    public ITypeOperandResolverFactory TypeOperands { get; } = typeOperands;
    public IMethodSpecializerFactory Specializers { get; } = specializers;
    public IManagedMethodOptimizerFactory Optimizers { get; } = optimizers;
    public IAttributeQueryMethodSpecializerFactory AttributeQueries { get; } = attributeQueries;
    public IDispatchTargetResolverFactory DispatchTargets { get; } = dispatchTargets;
    public ITypeRelationshipClassifierFactory TypeRelationships { get; } = typeRelationships;
    public ITypeRelationshipKeyResolverFactory TypeRelationshipKeys { get; } = typeRelationshipKeys;
    public IDelegateTypeRecognizerFactory DelegateTypes { get; } = delegateTypes;
    public IReachabilityInstructionAnalyzerFactory InstructionAnalyzers { get; } = instructionAnalyzers;
    public IReachableMethodAnalyzerFactory MethodAnalyzers { get; } = methodAnalyzers;
    public IImplicitExceptionDiscoveryFactory ExceptionDiscoveries { get; } = exceptionDiscoveries;
    public IBaseTypeResolverFactory BaseTypeResolvers { get; } = baseTypeResolvers;
    public IDelegateMethodClassifierFactory DelegateMethodClassifiers { get; } = delegateMethodClassifiers;
    public IDispatchSiteKeyBuilder DispatchSiteKeys { get; } = dispatchSiteKeys;
    public IControlFlowGraphBuilderFactory GraphBuilders { get; } = graphBuilders;
}

/// <summary>
/// What a compile's per-method analysis consults, built once from its metadata, settings
/// and platform. The whole-program analyzer and a standalone method analyzer are built from
/// the same parts, so a method analyzed alone is analyzed as the closure analyses it.
/// </summary>
internal sealed class MethodAnalysisParts
{
    private MethodAnalysisFactories _factories = null!;
    private IMethodBodyReader _methodBodies = null!;
    private ITypeRepository _typeRepository = null!;
    private IFieldRepository _fieldRepository = null!;
    private IMethodRepository _methodRepository = null!;
    private ITypeDefinitionResolver _typeDefinitions = null!;
    private ISymbolFormatter _symbols = null!;
    private IRuntimeIntrinsicRegistry _intrinsics = null!;
    private WasmOptimizationSettings _settings = null!;
    private int _nativeIntegerSize;
    private ConstantOperandReader _operands = null!;
    // The bodies constant folding reads: the specializer's, with string comparisons as the source wrote them.
    private IMethodSpecializer _foldedCallees = null!;

    public IBaseTypeResolver BaseTypes { get; private init; } = null!;
    public ITypeRelationshipClassifier Relationships { get; private init; } = null!;
    // The pairs Relationships has classified, recalled without classifying again.
    public IRememberedTypeRelationships RememberedRelationships { get; private init; } = null!;
    public TypeNumbering TypeNumbering { get; private init; } = null!;
    public ITypeRelationshipKeyResolver RelationshipKeys { get; private init; } = null!;
    public IDelegateTypeRecognizer DelegateTypeRecognizer { get; private init; } = null!;
    public ICalledMethodResolver Calls { get; private init; } = null!;
    // Answers attribute queries on a Type known only at run time, from the closure's run-time types.
    public IReachableProgramReducer RuntimeTypeAttributeQueries { get; private init; } = null!;
    // Answers DataAnnotations' validation table, from the closure's run-time types.
    public IReachableProgramReducer ValidatedPropertyTables { get; private init; } = null!;
    // Finds the attribute queries the settled program leaves to their run-time paths (NW1019).
    public Attributes.IUnplannedAttributeQueryFinder UnplannedAttributeQueries { get; private init; } = null!;
    public ITypeOperandResolver Types { get; private init; } = null!;
    public IReachabilityInstructionAnalyzer InstructionAnalyzer { get; private init; } = null!;
    public IMethodSpecializer Specializer { get; private init; } = null!;
    public IMethodRewriteRule? ConstantCallFolding { get; private set; }
    // MathF.Sin, Cos and Tan of a constant as their values, and the branches IsKnownConstant then decides.
    public IMethodRewriteRule? ConstantMathFolding { get; private set; }
    public IManagedMethodOptimizer Optimizer { get; private set; } = null!;
    public Loops.IVectorLoopMethodResolver VectorLoopMethods { get; private set; } = null!;
    public IDispatchTargetResolver DispatchTargets { get; private set; } = null!;
    // The calls a whole-program reduction chose to inline, which the optimizer's resolver reads.
    public Inlining.ProgramInliningChoices ProgramInlining { get; } = new();
    // What a body gives the receiver flow, summarized over the services the flow uses.
    public ReceiverFlow.IReceiverFlowFingerprinter FlowFingerprints { get; private init; } = null!;
    // The initializer a type's first use runs, which reachability adds; the closure and the optimizer read one answer.
    public ITypeInitializerResolver TypeInitializers { get; private init; } = null!;
    // The type initializers the static data holds instead, as the program builder reads them.
    public Constants.IPreinitializedTypeResolver PreinitializedTypes { get; private init; } = null!;
    public IModuleInitializerResolver ModuleInitializers { get; private init; } = null!;
    // Whether a static access may run its type's initializer, from the three above.
    public IStaticAccessInitializerClassifier StaticAccessInitializers { get; private init; } = null!;

    internal static MethodAnalysisParts Build(
        MethodAnalysisFactories factories,
        MetadataCompilationSnapshot metadata,
        ITypeRepository typeRepository,
        IFieldRepository fieldRepository,
        IMethodRepository methodRepository,
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver typeIdentities,
        IBaseTypeIdentityResolver baseTypeIdentities,
        IImplementedInterfaceResolver implementedInterfaces,
        IMethodBodyReader methodBodies,
        IMethodInstanceResolver methodInstances,
        IMethodImplementationResolver methodImplementations,
        ISymbolFormatter symbols,
        IRuntimeIntrinsicRegistry intrinsics,
        WasmOptimizationSettings optimizationSettings,
        PlatformWorldCapabilities world,
        ImmutableHashSet<EntityKey>? inliningExcludedCallers = null)
    {
        ArgumentNullException.ThrowIfNull(factories);
        var baseTypes = factories.BaseTypeResolvers.Create(
            typeFinder,
            typeIdentities,
            baseTypeIdentities);
        // One numbering for the memos over this compile's type pairs (TypeNumbering).
        var typeNumbering = new TypeNumbering();
        var typePairs = new TypePairMemo(typeNumbering);
        var relationships = factories.TypeRelationships.Create(
            typeFinder,
            typeDefinitions,
            typeIdentities,
            implementedInterfaces,
            baseTypes,
            typePairs);
        var relationshipKeys = factories.TypeRelationshipKeys.Create(
            typeFinder,
            typeDefinitions,
            typeIdentities,
            implementedInterfaces,
            baseTypes);
        var delegateTypeRecognizer = factories.DelegateTypes.Create(typeDefinitions, baseTypes);
        var delegateMethodClassifier = factories.DelegateMethodClassifiers.Create(
            delegateTypeRecognizer);
        var calls = factories.CalledMethods.Create(methodRepository, methodInstances, symbols);
        var types = factories.TypeOperands.Create(typeIdentities);
        var instructionAnalyzer = factories.InstructionAnalyzers.Create(
            typeFinder,
            typeIdentities,
            calls,
            types,
            factories.DispatchSiteKeys,
            delegateMethodClassifier,
            intrinsics);
        IMethodSpecializer Specializer(bool unrollsLiteralComparisons) => factories.Specializers.Create(
            typeDefinitions,
            typeRepository,
            methodRepository,
            methodInstances,
            symbols,
            fieldRepository,
            typeFinder,
            calls,
            methodImplementations,
            relationships,
            methodBodies,
            optimizationSettings,
            intrinsics,
            world,
            typeIdentities,
            new CompositeFormats.ToStringOnlyTypeClassifier(
                metadata.Types, typeDefinitions, typeIdentities, baseTypes, implementedInterfaces),
            new ClosedGenericConstraintClassifier(new ClosedGenericConstraintValidator(
                new MetadataGenericParameterConstraintReader(metadata, typeDefinitions),
                new GenericArgumentSpecialConstraintValidator(typeDefinitions, methodRepository, new NullableTypeResolver()),
                relationships,
                typeDefinitions)),
            factories.DispatchTargets.Create(
                typeFinder,
                typeDefinitions,
                methodRepository,
                methodImplementations,
                implementedInterfaces,
                methodInstances,
                symbols,
                relationships,
                baseTypes),
            delegateMethodClassifier,
            new NestedTypeResolver(metadata.Types),
            new UnsafeAccessorFieldExposure(metadata.Methods, new Metadata.UnsafeAccessors.UnsafeAccessorFieldExposureClassifier()),
            unrollsLiteralComparisons);
        var specializer = Specializer(unrollsLiteralComparisons: true);
        var attributeQueries = factories.AttributeQueries.Create(specializer, metadata, typeRepository,
            fieldRepository, methodRepository, typeFinder, typeDefinitions, typeIdentities, methodInstances,
            relationships, baseTypes, calls, types, symbols);
        specializer = attributeQueries.Specializer;
        // Constant folding reads a callee as its source compares strings: an unrolled comparison passes constants folding
        // does not represent, so it would not fold.
        var foldedCallees = new AttributeQueryMethodSpecializer(Specializer(unrollsLiteralComparisons: false),
            attributeQueries.Queries);
        var typeInitializers = new TypeInitializerResolver(methodRepository,
            new EffectFreeTypeInitializerClassifier(new CalleeMethodBodyReader(methodBodies), fieldRepository));
        Constants.IPreinitializedTypeResolver preinitializedTypes =
            optimizationSettings.StaticPreinitialization == StaticPreinitializationPolicy.ConstantInitializers
                ? new Constants.PreinitializedTypeResolver(methodRepository, typeRepository, fieldRepository,
                    new Constants.ConstantFieldStorageReader(typeDefinitions),
                    new Constants.StaticConstructorStoreReader(fieldRepository, methodRepository,
                        new CalleeMethodBodyReader(methodBodies), new BranchTargetFinder()))
                : Constants.EmptyPreinitializedTypeResolver.Instance;
        var moduleInitializers = new ModuleInitializerResolver(metadata.Types, metadata.Methods);
        var parts = new MethodAnalysisParts
        {
            TypeInitializers = typeInitializers,
            PreinitializedTypes = preinitializedTypes,
            ModuleInitializers = moduleInitializers,
            StaticAccessInitializers = new StaticAccessInitializerClassifier(typeRepository, typeInitializers,
                preinitializedTypes, moduleInitializers),
            RuntimeTypeAttributeQueries = attributeQueries.RuntimeTypeQueries,
            ValidatedPropertyTables = attributeQueries.ValidatedPropertyTables,
            UnplannedAttributeQueries = attributeQueries.UnplannedQueries,
            _factories = factories,
            _methodBodies = methodBodies,
            _typeRepository = typeRepository,
            _fieldRepository = fieldRepository,
            _methodRepository = methodRepository,
            _typeDefinitions = typeDefinitions,
            _symbols = symbols,
            _intrinsics = intrinsics,
            _settings = optimizationSettings,
            _nativeIntegerSize = world.NativeIntegerSize,
            _foldedCallees = foldedCallees,
            _operands = new ConstantOperandReader(calls, fieldRepository, typeRepository,
                new PreciseStaticConstructorClassifier(methodRepository)),
            BaseTypes = baseTypes,
            Relationships = relationships,
            RememberedRelationships = new RememberedTypeRelationships(typePairs),
            TypeNumbering = typeNumbering,
            RelationshipKeys = relationshipKeys,
            DelegateTypeRecognizer = delegateTypeRecognizer,
            Calls = calls,
            Types = types,
            InstructionAnalyzer = instructionAnalyzer,
            Specializer = specializer,
            FlowFingerprints = new ReceiverFlow.ReceiverFlowFingerprinter(new ReceiverFlow.ReceiverFlowSummarizerFactory(calls,
                types, fieldRepository, delegateTypeRecognizer, factories.DispatchSiteKeys,
                new ReceiverFlow.RuntimeWrittenFields(typeRepository), new ReceiverFlow.ReflectionObjectBounds(typeFinder, typeIdentities),
                typeIdentities, new ReceiverFlow.ReceiverFlowInlineArrays(typeDefinitions, fieldRepository))),
        };
        parts.ConstantCallFolding = optimizationSettings.ConstantCallFolding == ConstantCallFoldingPolicy.Conservative
            ? new ConstantCallFoldingRule(parts.ConstantCalls(), new MethodSpecializer(
            [
                new KnownSizeRewriter(calls, world.NativeIntegerSize),
                ConstantBranchFoldingFactory.Create(factories.GraphBuilders.Create()),
            ]))
            : null;
        parts.ConstantMathFolding = optimizationSettings.ConstantMathFolding == ConstantMathFoldingPolicy.SingleTrigonometry
            ? new ConstantCallFoldingRule(
                new SingleConstantCallRewriter(factories.GraphBuilders.Create(),
                    new ConstantValueFlow(new StackEffectResolver(OperandCalledMethodResolver.Instance)),
                    new FloatingConstantReader(), calls,
                    new SingleConstantCallEvaluator(intrinsics, new SingleTrigonometryCallClassifier(),
                        new MuslSingleTrigonometry())),
                new MethodSpecializer([ConstantBranchFoldingFactory.Create(factories.GraphBuilders.Create())]))
            : null;
        parts.DispatchTargets = factories.DispatchTargets.Create(
            typeFinder,
            typeDefinitions,
            methodRepository,
            methodImplementations,
            implementedInterfaces,
            methodInstances,
            symbols,
            relationships,
            baseTypes);
        parts.VectorLoopMethods = new Loops.VectorLoopMethodResolver(typeFinder, methodRepository, methodInstances, symbols);
        parts.Optimizer = factories.Optimizers.Create(
            methodBodies,
            typeRepository,
            fieldRepository,
            methodRepository,
            specializer,
            calls,
            intrinsics,
            // Folding before inlining sees constant arguments before they are spilled to locals.
            new MethodSpecializer(
            [
                .. parts.ConstantCallFolding is null ? [] : new[] { parts.ConstantCallFolding },
                .. parts.ConstantMathFolding is null ? [] : new[] { parts.ConstantMathFolding },
            ]),
            parts.DispatchTargets,
            new CachingFinalizerResolver(new FinalizerResolver(typeDefinitions, methodRepository, baseTypes)),
            typeDefinitions,
            new Loops.ArrayLoopMethodResolver(typeFinder, methodRepository, methodInstances, symbols),
            new Loops.SpanLengthResolver(typeFinder, methodRepository, methodInstances, symbols),
            parts.VectorLoopMethods,
            parts.StaticAccessInitializers,
            optimizationSettings,
            world.NativeIntegerSize,
            inliningExcludedCallers,
            parts.ProgramInlining);
        return parts;
    }

    internal IMethodRewriteRule ConstantCalls() => new ConstantCallRewriter(_factories.GraphBuilders.Create(), Calls,
        new ConstantCallEvaluator(new CalleeMethodBodyReader(_methodBodies), Calls, _typeDefinitions,
            new PreciseStaticConstructorClassifier(_methodRepository), _intrinsics, _operands,
            new ConstantComparisonEvaluator(_typeDefinitions), _foldedCallees),
        _operands,
        new EffectFreeLoadFinder(_fieldRepository, _typeRepository, new PreciseStaticConstructorClassifier(_methodRepository)));

    // One method analyzer; each worker of the closure gets its own.
    internal IReachableMethodAnalyzer CreateAnalyzer() => _factories.MethodAnalyzers.Create(
        _methodBodies,
        _typeRepository,
        _typeDefinitions,
        _fieldRepository,
        _methodRepository,
        Specializer,
        Optimizer,
        Calls,
        _intrinsics,
        VectorLoopMethods,
        StaticAccessInitializers,
        _settings,
        _nativeIntegerSize,
        _factories.ExceptionDiscoveries.Create(_methodRepository, _symbols, _intrinsics),
        InstructionAnalyzer);
}

/// <summary>A method analyzer, and a planner of the sites of what it analyzed.</summary>
internal sealed class StandaloneMethodAnalysis(IReachableMethodAnalyzer analyzer, IAnalyzedSitePlanner sites,
    ReceiverFlow.IReceiverFlowFingerprinter flowFingerprints)
{
    public IReachableMethodAnalyzer Analyzer { get; } = analyzer;
    public IAnalyzedSitePlanner Sites { get; } = sites;
    public ReceiverFlow.IReceiverFlowFingerprinter FlowFingerprints { get; } = flowFingerprints;
}

internal interface IStandaloneMethodAnalyzerFactory
{
    // A method analyzer built as the whole-program analyzer builds its own, for analyzing
    // single methods without the closure.
    StandaloneMethodAnalysis Create(
        MetadataCompilationSnapshot metadata,
        ITypeRepository typeRepository,
        IFieldRepository fieldRepository,
        IMethodRepository methodRepository,
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver typeIdentities,
        IBaseTypeIdentityResolver baseTypeIdentities,
        IImplementedInterfaceResolver implementedInterfaces,
        IMethodBodyReader methodBodies,
        IMethodInstanceResolver methodInstances,
        IMethodImplementationResolver methodImplementations,
        ISymbolFormatter symbols,
        IRuntimeIntrinsicRegistry intrinsics,
        WasmOptimizationSettings optimizationSettings,
        PlatformWorldCapabilities world,
        // Methods nothing is inlined into, since their functions came out over an engine limit.
        ImmutableHashSet<EntityKey>? inliningExcludedCallers = null);
}

internal sealed class StandaloneMethodAnalyzerFactory(
    ICalledMethodResolverFactory calledMethods,
    ITypeOperandResolverFactory typeOperands,
    IMethodSpecializerFactory specializers,
    IManagedMethodOptimizerFactory optimizers,
    IAttributeQueryMethodSpecializerFactory attributeQueries,
    IDispatchTargetResolverFactory dispatchTargets,
    ITypeRelationshipClassifierFactory typeRelationships,
    ITypeRelationshipKeyResolverFactory typeRelationshipKeys,
    IDelegateTypeRecognizerFactory delegateTypes,
    IReachabilityInstructionAnalyzerFactory instructionAnalyzers,
    IReachableMethodAnalyzerFactory methodAnalyzers,
    IImplicitExceptionDiscoveryFactory exceptionDiscoveries,
    IBaseTypeResolverFactory baseTypeResolvers,
    IDelegateMethodClassifierFactory delegateMethodClassifiers,
    IDispatchSiteKeyBuilder dispatchSiteKeys,
    IControlFlowGraphBuilderFactory graphBuilders,
    ITypeTestPlannerFactory typeTestPlanners) : IStandaloneMethodAnalyzerFactory
{
    public StandaloneMethodAnalysis Create(
        MetadataCompilationSnapshot metadata,
        ITypeRepository typeRepository,
        IFieldRepository fieldRepository,
        IMethodRepository methodRepository,
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver typeIdentities,
        IBaseTypeIdentityResolver baseTypeIdentities,
        IImplementedInterfaceResolver implementedInterfaces,
        IMethodBodyReader methodBodies,
        IMethodInstanceResolver methodInstances,
        IMethodImplementationResolver methodImplementations,
        ISymbolFormatter symbols,
        IRuntimeIntrinsicRegistry intrinsics,
        WasmOptimizationSettings optimizationSettings,
        PlatformWorldCapabilities world,
        ImmutableHashSet<EntityKey>? inliningExcludedCallers = null)
    {
        var parts = MethodAnalysisParts.Build(
            new(calledMethods, typeOperands, specializers, optimizers, attributeQueries, dispatchTargets,
                typeRelationships, typeRelationshipKeys, delegateTypes, instructionAnalyzers, methodAnalyzers,
                exceptionDiscoveries, baseTypeResolvers, delegateMethodClassifiers, dispatchSiteKeys, graphBuilders),
            metadata, typeRepository, fieldRepository, methodRepository, typeFinder, typeDefinitions, typeIdentities,
            baseTypeIdentities, implementedInterfaces, methodBodies, methodInstances, methodImplementations, symbols,
            intrinsics, optimizationSettings, world, inliningExcludedCallers);
        return new(parts.CreateAnalyzer(), new AnalyzedSitePlanner(
            new DispatchCandidateIndexFactory(parts.Relationships, parts.RelationshipKeys, parts.RememberedRelationships), parts.DispatchTargets,
            new DispatchSiteTargetSelector(parts.Relationships, parts.RelationshipKeys),
            typeTestPlanners.Create(parts.Types, parts.Relationships, parts.RelationshipKeys)), parts.FlowFingerprints);
    }
}
