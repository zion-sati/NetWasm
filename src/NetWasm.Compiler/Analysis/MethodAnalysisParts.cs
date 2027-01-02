// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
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
    IControlFlowGraphBuilderFactory graphBuilders,
    ITypedStackValidatorFactory stackValidators)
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
    public ITypedStackValidatorFactory StackValidators { get; } = stackValidators;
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
    private bool _failedChecksTrap;
    private ImmutableArray<(string Name, string Value)> _runtimeProperties;
    private ConstantOperandReader _operands = null!;
    // The bodies constant folding reads: the specializer's, with string comparisons as the source wrote them.
    private IMethodSpecializer _foldedCallees = null!;

    public IBaseTypeResolver BaseTypes { get; private init; } = null!;
    public ITypeRelationshipClassifier Relationships { get; private init; } = null!;
    // The pairs Relationships has classified, recalled without classifying again.
    public IRememberedTypeRelationships RememberedRelationships { get; private init; } = null!;
    public TypeNumbering TypeNumbering { get; private init; } = null!;
    public ITypeRelationshipKeyResolver RelationshipKeys { get; private init; } = null!;
    public Layout.IPlacedReferenceReader PlacedReferences { get; private init; } = null!;
    public IRetypedReferenceClassifier RetypedReferences { get; private init; } = null!;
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
    // What a rewrite reads of another method's body, and what an edit of that body then changes for the method's callers.
    public CalleeFacts.CalleeReaders CalleeReaders { get; private init; } = null!;
    public CalleeFacts.ICallerViewFingerprinter CallerViews { get; private init; } = null!;
    public CalleeFacts.IEvaluatedMethodLedger EvaluatedMethods { get; } = new CalleeFacts.EvaluatedMethodLedger();
    public IMethodRewriteRule? ConstantCallFolding { get; private set; }
    // MathF.Sin, Cos and Tan of a constant as their values, and the branches IsKnownConstant then decides.
    public IMethodRewriteRule? ConstantMathFolding { get; private set; }
    // What an inlined method asks of a constant it was passed (RuntimeHelpers.IsKnownConstant), and the branches the answer decides.
    public IMethodRewriteRule? KnownLocalConstantFolding { get; private set; }
    // The length of an array made with a constant one, and the branches it decides.
    public IMethodRewriteRule? KnownArrayLengthFolding { get; private set; }
    // Type tests the types of a body's values decide, and the branches they take, for each round of inlining.
    public ImmutableArray<IMethodRewriteRule> TypeFactFolding { get; private set; } = [];
    public IMethodRewriteRule? FreshFieldFolding { get; private set; }
    public IManagedMethodOptimizer Optimizer { get; private set; } = null!;
    public Loops.IVectorLoopMethodResolver VectorLoopMethods { get; private set; } = null!;
    public IDispatchTargetResolver DispatchTargets { get; private set; } = null!;
    // The calls a whole-program reduction chose to inline, which the optimizer's resolver reads.
    public Inlining.ProgramInliningChoices ProgramInlining { get; } = new();
    // The calls a whole-program reduction allowed a test of their receiver's class, which the fusion rounds read.
    public Fusion.Guards.ClassTestChoices ClassTests { get; } = new();
    // What a body gives the receiver flow, summarized over the services the flow uses.
    public ReceiverFlow.IReceiverFlowFingerprinter FlowFingerprints { get; private init; } = null!;
    // The initializer a type's first use runs, which reachability adds; the closure and the optimizer read one answer.
    public ITypeInitializerResolver TypeInitializers { get; private init; } = null!;
    public TypeNames.IClosedTypeNameReader ClosedTypeNames { get; private init; } = null!;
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
            intrinsics,
            world.Barebones);
        var ownStatics = new OwnStaticFieldClassifier(new StaticFieldOwnerReader(fieldRepository));
        var calleeReaders = CalleeFacts.CalleeReadersFactory.Create(new CalleeMethodBodyReader(methodBodies), calls, typeRepository,
            typeDefinitions, fieldRepository, methodRepository, symbols, intrinsics, new LibraryMessages.LibraryStringTable(metadata),
            new DecidedBranchFinder(calls, new FeatureSwitchGetterValueSelector(world.FeatureSwitches,
                new FeatureSwitchStubValueSelector(world.FeatureSwitches))),
            ReplaceableMethodClassifierFactory.Create(optimizationSettings.PatchableAssemblies), ownStatics);
        var nestedTypes = new NestedTypeResolver(metadata.Types);
        var accessorFields = new UnsafeAccessorFieldExposure(metadata.Methods, new Metadata.UnsafeAccessors.UnsafeAccessorFieldExposureClassifier());
        var castables = TypeFacts.TypeFactRuleFactory.Castables(metadata.Types, typeFinder, typeIdentities, typeDefinitions, relationships);
        var placedReferences = Layout.PlacedReferenceReaderFactory.Create(typeDefinitions, fieldRepository, world.NativeIntegerSize);
        var retypedReferences = new RetypedReferenceClassifier(metadata.Types, typeIdentities, placedReferences, relationships);
        var typeTests = TypeFacts.TypeFactRuleFactory.Decider(typeDefinitions, relationships, castables, retypedReferences);
        var unextendedClasses = TypeFacts.TypeFactRuleFactory.UnextendedClasses(metadata.Types, typeDefinitions, typeIdentities, baseTypeIdentities,
            retypedReferences);
        // Without the type names file a type reads as its ID, so a program built without it holds no name as text either.
        TypeNames.IClosedTypeNameReader typeNames =
            optimizationSettings.ConstantCallFolding == ConstantCallFoldingPolicy.Conservative &&
            world.FeatureSwitches.GetValueOrDefault(Symbols.TypeNamesFeatureSwitch.Name)
                ? new TypeNames.ClosedTypeNameReader(new Symbols.RuntimeTypeNameFormatter(new Symbols.RuntimeTypeNameReader()),
                    typeDefinitions, new Layout.RuntimeTypeAssemblyResolver(typeDefinitions),
                    new AssemblyIdentityFormatter(metadata.Assemblies))
                : new TypeNames.UnreadTypeNameReader();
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
            calleeReaders,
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
            InterfaceMembers.StaticInterfaceMethodResolverFactory.Create(methodImplementations, implementedInterfaces, methodInstances,
                symbols, relationships, baseTypes),
            delegateMethodClassifier,
            nestedTypes,
            accessorFields,
            typeTests,
            unextendedClasses,
            typeNames,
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
        var typeInitializers = new TypeInitializerResolver(methodRepository, calleeReaders.EffectFreeInitializers);
        Constants.IPreinitializedTypeResolver preinitializedTypes =
            optimizationSettings.StaticPreinitialization == StaticPreinitializationPolicy.ConstantInitializers
                ? new Constants.PreinitializedTypeResolver(methodRepository, typeRepository, fieldRepository,
                    new Constants.ConstantFieldStorageReader(typeDefinitions),
                    calleeReaders.ConstructorStores)
                : Constants.EmptyPreinitializedTypeResolver.Instance;
        var moduleInitializers = new ModuleInitializerResolver(metadata.Types, metadata.Methods);
        var parts = new MethodAnalysisParts
        {
            PlacedReferences = placedReferences,
            RetypedReferences = retypedReferences,
            TypeInitializers = typeInitializers,
            ClosedTypeNames = typeNames,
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
            _failedChecksTrap = world.Barebones,
            _runtimeProperties = world.RuntimeProperties,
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
            CalleeReaders = calleeReaders,
            CallerViews = CalleeFacts.CallerViewFingerprinterFactory.Create(calleeReaders, typeRepository, fieldRepository, optimizationSettings.Mode),
            FlowFingerprints = new ReceiverFlow.ReceiverFlowFingerprinter(new ReceiverFlow.ReceiverFlowSummarizerFactory(calls,
                types, fieldRepository, delegateTypeRecognizer, factories.DispatchSiteKeys,
                new ReceiverFlow.RuntimeWrittenFields(typeRepository), new ReceiverFlow.ReflectionObjectBounds(typeFinder, typeIdentities),
                typeIdentities, new ReceiverFlow.ReceiverFlowInlineArrays(typeDefinitions, fieldRepository), placedReferences)),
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
                    new ConstantValueFlow(new StackEffectResolver(OperandCalledMethodResolver.Instance), UnreadStaticArrayLengths.Instance),
                    new FloatingConstantReader(), calls,
                    new SingleConstantCallEvaluator(intrinsics, new SingleTrigonometryCallClassifier(),
                        new MuslSingleTrigonometry())),
                new MethodSpecializer([ConstantBranchFoldingFactory.Create(factories.GraphBuilders.Create())]))
            : null;
        parts.KnownLocalConstantFolding = optimizationSettings.ConstantCallFolding == ConstantCallFoldingPolicy.Conservative
            ? new ConstantCallFoldingRule(
                new KnownLocalConstantRewriter(intrinsics, factories.GraphBuilders.Create(),
                    new ConstantValueFlow(new StackEffectResolver(OperandCalledMethodResolver.Instance), UnreadStaticArrayLengths.Instance)),
                new MethodSpecializer([ConstantBranchFoldingFactory.Create(factories.GraphBuilders.Create())]))
            : null;
        // An inlined callee tests whether the array its caller passed is empty.
        var staticArrays = new StaticArrayLengthReader(fieldRepository, typeRepository, methodRepository, new CalleeMethodBodyReader(methodBodies),
            new BranchTargetFinder(), ownStatics);
        parts.KnownArrayLengthFolding = optimizationSettings.ConstantCallFolding == ConstantCallFoldingPolicy.Conservative
            ? new ConstantCallFoldingRule(
                new KnownArrayLengthRewriter(factories.GraphBuilders.Create(),
                    new ConstantValueFlow(new StackEffectResolver(OperandCalledMethodResolver.Instance), staticArrays), staticArrays,
                    new IntegerComparisonOperationDecider()),
                new MethodSpecializer([ConstantBranchFoldingFactory.Create(factories.GraphBuilders.Create())]))
            : null;
        // An inlined callee tests the type of what its caller passed, which only the local it is stored to still tells.
        parts.TypeFactFolding = optimizationSettings.Devirtualization == DevirtualizationPolicy.ExactType
            ?
            [
                .. TypeFacts.TypeFactRuleFactory.Create(
                    factories.GraphBuilders.Create(),
                    factories.StackValidators.Create(typeRepository, fieldRepository, methodRepository),
                    calls,
                    fieldRepository,
                    typeDefinitions,
                    typeTests)
                    .Select(rule => new ConstantCallFoldingRule(rule,
                        new MethodSpecializer([ConstantBranchFoldingFactory.Create(factories.GraphBuilders.Create())]))),
            ]
            : [];
        // An inlined method tests what the object it is called on holds, which the object's constructor may just have set.
        var runningBodies = new RunningBodyClassifier(intrinsics, new ProgramFactQueries(typeFinder, methodRepository),
            new SuspendPathMarkerClassifier(typeRepository));
        parts.FreshFieldFolding = optimizationSettings.AllocationScalarReplacement == AllocationScalarReplacementPolicy.NonEscapingObjects
            ? new ConstantCallFoldingRule(parts.FreshFields(runningBodies, typeFinder, delegateMethodClassifier),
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
        var nonNull = NonNullBodyFlowFactory.Create(
            factories.GraphBuilders.Create(),
            factories.StackValidators.Create(typeRepository, fieldRepository, methodRepository),
            calls);
        var cachedDelegateWindows = new KnownArguments.CachedDelegateWindowFinder();
        var cachedDelegateNests = new KnownArguments.CachedDelegateNestReader(fieldRepository, typeRepository, methodRepository, nestedTypes, accessorFields,
            new CalleeMethodBodyReader(methodBodies), calls, new NonFallthroughEntryFinder(), cachedDelegateWindows);
        var cachedDelegateFields = new KnownArguments.CachedDelegateFieldClassifier(cachedDelegateNests);
        parts.Optimizer = factories.Optimizers.Create(
            methodBodies,
            typeRepository,
            fieldRepository,
            methodRepository,
            specializer,
            calls,
            intrinsics,
            runningBodies,
            // Folding before inlining sees constant arguments before they are spilled to locals.
            new MethodSpecializer(
            [
                .. parts.ConstantCallFolding is null ? [] : new[] { parts.ConstantCallFolding },
                .. parts.ConstantMathFolding is null ? [] : new[] { parts.ConstantMathFolding },
                .. parts.KnownLocalConstantFolding is null ? [] : new[] { parts.KnownLocalConstantFolding },
                .. parts.KnownArrayLengthFolding is null ? [] : new[] { parts.KnownArrayLengthFolding },
                .. parts.TypeFactFolding,
                .. parts.FreshFieldFolding is null ? [] : new[] { parts.FreshFieldFolding },
                // A small barebones module's literals can be most of its bytes.
                .. world.Barebones
                    ? new[] { parts.LiteralNullTests(optimizationSettings.ConditionalSelects) }
                    : [],
            ]),
            parts.DispatchTargets,
            new CachingFinalizerResolver(new FinalizerResolver(typeDefinitions, methodRepository, baseTypes)),
            typeDefinitions,
            new Loops.ArrayLoopMethodResolver(typeFinder, methodRepository, methodInstances, symbols),
            new Loops.SpanLengthResolver(typeFinder, methodRepository, methodInstances, symbols),
            parts.VectorLoopMethods,
            parts.StaticAccessInitializers,
            new Fusion.ObjectCreationMethodResolver(typeFinder, methodRepository),
            new ReturnedArguments.ReturnedValueMembersResolver(typeFinder, methodRepository, fieldRepository),
            delegateMethodClassifier,
            optimizationSettings,
            world.NativeIntegerSize,
            inliningExcludedCallers,
            parts.ProgramInlining,
            optimizationSettings.ObjectFusionBudget == 0
                ? null
                : [
                    .. KnownArguments.HeldDelegateRulesFactory.Create(
                        factories.GraphBuilders.Create(),
                        factories.StackValidators.Create(typeRepository, fieldRepository, methodRepository),
                        calls,
                        parts.DispatchTargets,
                        delegateMethodClassifier,
                        relationships,
                        typeTests,
                        typeDefinitions,
                        typeFinder,
                        fieldRepository,
                        cachedDelegateWindows,
                        cachedDelegateFields,
                        new CalleeMethodBodyReader(methodBodies),
                        intrinsics,
                        symbols,
                        nonNull,
                        optimizationSettings.KnownArgumentSpecialization == KnownArgumentSpecializationPolicy.Copies),
                    Devirtualization.ExactClassCallRewriterFactory.Create(
                        factories.GraphBuilders.Create(),
                        factories.StackValidators.Create(typeRepository, fieldRepository, methodRepository),
                        calls,
                        delegateMethodClassifier,
                        parts.DispatchTargets,
                        new CalleeMethodBodyReader(methodBodies),
                        fieldRepository,
                        unextendedClasses,
                        nonNull),
                    StateThreading.Entries.IdleStartRewriterFactory.Create(
                        factories.GraphBuilders.Create(),
                        factories.StackValidators.Create(typeRepository, fieldRepository, methodRepository),
                        new NonThrowingInstructionClassifier(),
                        new Fusion.ReplaceableBoxTypeReader(new Allocations.BoxedStructReader(new NullableTypeResolver()))),
                    .. Allocations.BoxedLocals.BoxedLocalRulesFactory.Create(
                        calls,
                        parts.DispatchTargets,
                        new CalleeMethodBodyReader(methodBodies),
                        typeDefinitions,
                        nonNull),
                ],
            // A small barebones module's loops can be most of its bytes.
            computesLoopFinalValues: world.Barebones,
            nonNull: nonNull,
            unusedCachedDelegates: optimizationSettings.ObjectFusionBudget == 0
                ? null
                : KnownArguments.UnusedCachedDelegateRuleFactory.Create(cachedDelegateWindows, cachedDelegateFields,
                    new KnownArguments.CachedDelegateReadClassifier(cachedDelegateNests), fieldRepository,
                    typeRepository, methodRepository, new CalleeMethodBodyReader(methodBodies), calls, runningBodies, ownStatics),
            classTests: optimizationSettings.MadeObjectClassTests == MadeObjectClassTestPolicy.Disabled ? null : parts.ClassTests,
            throws: world.Throws);
        return parts;
    }

    internal IMethodRewriteRule ConstantCalls() => new SupportedRewriteRule(
        new LiteralLocalLoadRewriter(_factories.GraphBuilders.Create(), KnownLengthAnalyzerFactory.Create(
            _factories.StackValidators.Create(_typeRepository, _fieldRepository, _methodRepository), Calls)),
        new ConstantCallRewriter(_factories.GraphBuilders.Create(), Calls,
            new ConstantCallEvaluator(new CalleeFacts.RecordingCalleeMethodBodyReader(new CalleeMethodBodyReader(_methodBodies), EvaluatedMethods), Calls, _typeDefinitions,
                new PreciseStaticConstructorClassifier(_methodRepository), _intrinsics, _operands,
                new FirstKnownCallEvaluator([new ConstantComparisonEvaluator(_typeDefinitions), new RuntimePropertyEvaluator(_symbols, _runtimeProperties)]),
                _foldedCallees,
                new ClosedTypeIdentityComparer(_typeDefinitions)),
            _operands,
            new EffectFreeLoadFinder(_fieldRepository, _typeRepository, new PreciseStaticConstructorClassifier(_methodRepository))));

    // The answers it loads are a choice between 1 and 0, which a select makes.
    private IMethodRewriteRule LiteralNullTests(ConditionalSelectPolicy selects)
    {
        var folder = new LiteralNullTestFolder(_factories.GraphBuilders.Create());
        var argumentKinds = new ArgumentKindReader();
        return selects == ConditionalSelectPolicy.Enabled
            ? new ConstantCallFoldingRule(folder, new MethodSpecializer(
            [
                new ConditionalSelectRewriter(_factories.GraphBuilders.Create(),
                    _factories.StackValidators.Create(_typeRepository, _fieldRepository, _methodRepository),
                    new PureValueReader(new PureInstructionEffectReader(argumentKinds), new IntegerConstantReader()),
                    argumentKinds, new BranchEntryCounter()),
            ]))
            : folder;
    }

    private IMethodRewriteRule FreshFields(IRunningBodyClassifier runningBodies, ITypeFinder typeFinder, IDelegateMethodClassifier delegateMethods)
    {
        var methodBodies = new CalleeMethodBodyReader(_methodBodies);
        var initializationTriggers = new MethodInitializationTriggerClassifier(_typeRepository,
            new PreciseStaticConstructorClassifier(_methodRepository));
        return FreshObjects.FreshFieldRuleFactory.Create(_factories.GraphBuilders.Create(), methodBodies, Calls, _typeRepository,
            _fieldRepository, typeFinder, delegateMethods, _typeDefinitions, Relationships,
            new CachingFinalizerResolver(new FinalizerResolver(_typeDefinitions, _methodRepository, BaseTypes)), BaseTypes, initializationTriggers,
            new Allocations.ConstantGetterReader(methodBodies, runningBodies, initializationTriggers));
    }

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
        _factories.ExceptionDiscoveries.Create(_methodRepository, _symbols, _intrinsics, _failedChecksTrap),
        InstructionAnalyzer,
        CalleeReaders.Comparisons,
        CallerViews);
}

/// <summary>An analyzer of single methods, a planner of the sites of what it analyzed, and what fingerprints what they add.</summary>
internal sealed class StandaloneMethodAnalysis(EditedMethods.ISettledMethodAnalyzer analyzer, IAnalyzedSitePlanner sites,
    IMethodContributionFingerprinter fingerprints, IMethodContributionReader contributions, IReachableMethodAnalyzer methods, IAnsweredDeclarationFinder answers,
    TypeSwitches.ITypeSwitchBodyFolder comparisons)
{
    // Analyzes a body as it is given, without the reductions.
    public IReachableMethodAnalyzer Methods { get; } = methods;
    public EditedMethods.ISettledMethodAnalyzer Analyzer { get; } = analyzer;
    public IAnalyzedSitePlanner Sites { get; } = sites;
    public IMethodContributionFingerprinter Fingerprints { get; } = fingerprints;
    public IMethodContributionReader Contributions { get; } = contributions;
    public IAnsweredDeclarationFinder Answers { get; } = answers;
    public TypeSwitches.ITypeSwitchBodyFolder Comparisons { get; } = comparisons;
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
        bool provesYoungConstructors,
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
    ITypedStackValidatorFactory stackValidators,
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
        bool provesYoungConstructors,
        ImmutableHashSet<EntityKey>? inliningExcludedCallers = null)
    {
        var parts = MethodAnalysisParts.Build(
            new(calledMethods, typeOperands, specializers, optimizers, attributeQueries, dispatchTargets,
                typeRelationships, typeRelationshipKeys, delegateTypes, instructionAnalyzers, methodAnalyzers,
                exceptionDiscoveries, baseTypeResolvers, delegateMethodClassifiers, dispatchSiteKeys, graphBuilders,
                stackValidators),
            metadata, typeRepository, fieldRepository, methodRepository, typeFinder, typeDefinitions, typeIdentities,
            baseTypeIdentities, implementedInterfaces, methodBodies, methodInstances, methodImplementations, symbols,
            intrinsics, optimizationSettings, world, inliningExcludedCallers);
        var candidates = new DispatchCandidateIndexFactory(parts.Relationships, parts.RelationshipKeys, parts.RememberedRelationships);
        var sites = new AnalyzedSitePlanner(
            optimizationSettings.ProgramTypes == ProgramTypesPolicy.Open
                ? new OpenSlotTargetFinder(candidates, new DeclarationTargetResolver(parts.DispatchTargets))
                : new BoundedSlotTargetFinder(candidates, new DeclarationTargetResolver(parts.DispatchTargets)),
            new DispatchSiteTargetSelector(parts.Relationships, parts.RelationshipKeys),
            typeTestPlanners.Create(parts.Types, parts.Relationships, parts.RelationshipKeys, optimizationSettings.ProgramTypes),
            SharedObjectDispatchResolverFactory.Create(typeFinder, methodRepository, methodInstances, symbols, optimizationSettings.ProgramTypes),
            new SharedObjectCallClassifier(new ObjectDispatchSharing(optimizationSettings.ObjectDispatch)),
            optimizationSettings.ProgramTypes);
        var reductions = EditedMethods.BodyReductionsFactory.Create(parts, metadata, typeRepository, fieldRepository, methodRepository,
            typeFinder, typeDefinitions, typeIdentities, implementedInterfaces, methodInstances, symbols, graphBuilders,
            optimizationSettings, intrinsics);
        IMethodContributionReader contributions = optimizationSettings.ReceiverFlowDispatch == ReceiverFlowDispatchPolicy.NoCall
            ? new OwnContributionReader()
            : new ReceiverFlow.FlowContributionReader(parts.FlowFingerprints);
        var methods = parts.CreateAnalyzer();
        return new(EditedMethods.SettledMethodAnalyzerFactory.Create(
            new EditedMethods.AddressedMethodAnalyzer(methods, new IntrinsicAddressBodyPlanner(intrinsics)), sites, reductions, contributions,
            new RuntimeAsync.VirtualDirectCalls.VirtualCallTargetFinder(parts.DelegateTypeRecognizer,
                new RuntimeAsync.VirtualDirectCalls.DeclinableMethodProver(intrinsics)),
            new RuntimeAsync.VirtualDirectCalls.RuntimeAsyncMethodFinder(typeFinder, methodRepository, RuntimeAsync.RuntimeAsyncVirtualRequest.Name),
            optimizationSettings.ProgramTypes,
            provesYoungConstructors ? new InstanceMethodReferenceReader(parts.Calls) : null), sites,
            MethodContributionComposition.CreateFingerprinter(optimizationSettings.PatchAppends,
                ReplaceableMethodClassifierFactory.Create(optimizationSettings.PatchableAssemblies), parts.CallerViews, typeRepository, fieldRepository), contributions, methods,
            new AnsweredDeclarationFinder(candidates, parts.DispatchTargets),
            TypeSwitches.TypeSwitchBodyFolderComposition.Create(graphBuilders.Create(), stackValidators.Create(typeRepository, fieldRepository, methodRepository)));
    }
}
