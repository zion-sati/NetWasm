// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.DeadValues;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis;

internal sealed class ManagedMethodOptimizerFactory(
    ITypedStackValidatorFactory stackValidators,
    IControlFlowGraphBuilderFactory graphBuilders,
    Arrays.IArrayBoundsCheckEliminatorFactory arrayBounds,
    Arrays.IRepeatedArrayAccessEliminatorFactory repeatedAccesses,
    NullChecks.IObjectNullCheckEliminatorFactory constructedObjects,
    NullChecks.IByRefNullCheckEliminatorFactory byRefNullChecks,
    IIntegerCheckEliminatorFactory integerChecks) : IManagedMethodOptimizerFactory
{
    private readonly ITypedStackValidatorFactory _stackValidators = stackValidators ??
        throw new ArgumentNullException(nameof(stackValidators));
    private readonly IControlFlowGraphBuilderFactory _graphBuilders = graphBuilders ??
        throw new ArgumentNullException(nameof(graphBuilders));
    private readonly Arrays.IArrayBoundsCheckEliminatorFactory _arrayBounds = arrayBounds ??
        throw new ArgumentNullException(nameof(arrayBounds));
    private readonly Arrays.IRepeatedArrayAccessEliminatorFactory _repeatedAccesses = repeatedAccesses ??
        throw new ArgumentNullException(nameof(repeatedAccesses));
    private readonly NullChecks.IObjectNullCheckEliminatorFactory _constructedObjects = constructedObjects ??
        throw new ArgumentNullException(nameof(constructedObjects));
    private readonly NullChecks.IByRefNullCheckEliminatorFactory _byRefNullChecks = byRefNullChecks ??
        throw new ArgumentNullException(nameof(byRefNullChecks));
    private readonly IIntegerCheckEliminatorFactory _integerChecks = integerChecks ??
        throw new ArgumentNullException(nameof(integerChecks));

    public IManagedMethodOptimizer Create(
        IMethodBodyReader methodBodies,
        ITypeRepository types,
        IFieldRepository fields,
        IMethodRepository methods,
        IMethodSpecializer specializer,
        ICalledMethodResolver calledMethods,
        IRuntimeIntrinsicRegistry intrinsics,
        IMethodSpecializer constantCallFolding,
        IDispatchTargetResolver dispatchTargets,
        IFinalizerResolver finalizers,
        ITypeDefinitionResolver typeDefinitions,
        IArrayLoopMethodResolver arrayLoopMethods,
        ISpanLengthResolver spanLengths,
        IVectorLoopMethodResolver vectorLoopMethods,
        IStaticAccessInitializerClassifier staticInitializers,
        WasmOptimizationSettings settings,
        int nativeIntegerSize,
        ImmutableHashSet<EntityKey>? inliningExcludedCallers = null,
        IMembership<(string Caller, string Callee)>? programInlining = null)
    {
        ArgumentNullException.ThrowIfNull(methodBodies);
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(specializer);
        ArgumentNullException.ThrowIfNull(calledMethods);
        ArgumentNullException.ThrowIfNull(intrinsics);
        ArgumentNullException.ThrowIfNull(constantCallFolding);
        ArgumentNullException.ThrowIfNull(dispatchTargets);
        ArgumentNullException.ThrowIfNull(finalizers);
        ArgumentNullException.ThrowIfNull(typeDefinitions);
        ArgumentNullException.ThrowIfNull(arrayLoopMethods);
        ArgumentNullException.ThrowIfNull(spanLengths);
        ArgumentNullException.ThrowIfNull(vectorLoopMethods);
        ArgumentNullException.ThrowIfNull(staticInitializers);
        ArgumentNullException.ThrowIfNull(settings);
        var graphBuilder = _graphBuilders.Create();
        var stackValidator = _stackValidators.Create(types, fields, methods);
        var depths = new StackDepthFitter(graphBuilder, stackValidator);
        var calleeBodies = new CalleeMethodBodyReader(methodBodies);
        var staticDataViews = new StaticDataViewEliminator(
            calledMethods,
            new StaticDataViewResolver(
                calleeBodies,
                specializer,
                types,
                methods),
            settings.StaticDataViewElimination);
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var staticAccesses = new StaticFieldAccessClassifier();
        var staticOwners = new StaticFieldOwnerReader(fields);
        var pureCalls = new PureMathCallClassifier();
        var comparisons = new IntegerComparisonOperationDecider();
        var slotTypes = new SlotDeclaredTypeReader(new ArgumentTypeReader());
        var marks = new VersionMarkReader(intrinsics);
        var fieldLoadEffects = new FieldLoadEffectsFactory(calledMethods, pureCalls, marks, fields, new OverwrittenContainerFinder(),
            staticInitializers, slotTypes, new AddressTakenVariableFinder());
        var handlerInstructions = new HandlerInstructionFinder();
        var writtenSlots = new WrittenSlotFinder();
        var skippableInstructions = new SkippableLoopInstructionFinder();
        var slotAccesses = new SlotAccessReader();
        var loopWrites = new LoopWriteSummarizer(slotAccesses);
        var integerConstants = new IntegerConstantReader();
        // Each body's instruction effects, its calls to methods the whole program found do nothing and its reads that
        // cannot throw taking none.
        var effectClassifiers = new InstructionEffectClassifierFactory(
            new InstructionEffectClassifier(intrinsics, pureCalls, marks, integerConstants), new DirectCallReader(),
            NullChecks.ObjectNullCheckEliminatorFactory.Planner(dominance, calledMethods, intrinsics));
        var induction = new ArrayLoopInductionAnalyzerFactory().Create(dominance);
        // The innermost loops a reference that moves with a counter can serve, for the address induction passes.
        var countedLoops = new CountedLoopFinder(new InnermostLoopFinder(), new QuietLoopProver(intrinsics), new LoopCounterFinder());
        var arrayBounds = _arrayBounds.Create(graphBuilder, stackValidator, dominance, intrinsics, settings,
            new ArrayLoopNonZeroReadServices(calledMethods, intrinsics, vectorLoopMethods));
        var initializationTriggers = new MethodInitializationTriggerClassifier(types,
            new PreciseStaticConstructorClassifier(methods));
        var accessors = new SimpleValueTypeAccessorCanonicalizer(
            calleeBodies,
            calledMethods,
            fields,
            settings.AddressTakenValuePromotion,
            initializationTriggers);
        var vectorLanes = new VectorLaneFields(fields, typeDefinitions);
        var joinedAddresses = new JoinedLocalAddressesFactory(
            new MethodBodyValueOriginAnalysis(graphBuilder, stackValidator, new StackValueOriginAnalysis()));
        var structShapes = new StructSplitShapes(typeDefinitions, fields);
        var nullableTypes = new Core.Types.NullableTypeResolver();
        return new ManagedMethodOptimizationPipeline(
            staticDataViews,
            constantCallFolding,
            new MethodSpecializer(
            [
                new ConstantCallFoldingRule(
                    new UnfoldedKnownConstantRewriter(intrinsics,
                        settings.ConstantCallFolding == ConstantCallFoldingPolicy.Conservative),
                    new MethodSpecializer([ConstantBranchFoldingFactory.Create(graphBuilder)])),
            ]),
            ManagedMethodInlinerFactory.Create(
                InliningResolver(new ManagedInliningResolver(
                    calleeBodies,
                    new AccessorCanonicalizingMethodSpecializer(specializer, accessors),
                    calledMethods,
                    new ManagedInliningBodyValidator(
                        graphBuilder,
                        stackValidator),
                    settings.ManagedMethodInlining,
                    initializationTriggers,
                    intrinsics,
                    joinedAddresses,
                    new InlineChainRecursionClassifier(),
                    new CompilerHandledCallClassifier(intrinsics),
                    new InPlaceReceiverDecider(),
                    new LocalAddressArgumentFinder(),
                    ManagedInliningResolver.SmallBodyInstructionLimit,
                    ManagedInliningResolver.LeafBodyInstructionLimit,
                    ManagedInliningResolver.LoopBodyInstructionLimit,
                    ManagedInliningResolver.LeafBodyILBytes,
                    programInlining), inliningExcludedCallers),
                new TerminalContinuationInliningPlanner(
                    new TerminalCallSiteChecker(), new TerminalSuffixReader(), new SuffixBranchChecker()),
                joinedAddresses),
            graphBuilder,
            stackValidator,
            accessors,
            arrayBounds,
            new ArrayLoopUnroller(graphBuilder, stackValidator,
                // Bound expanded CIL work, not a presumed native cache capacity.
                new ArrayLoopUnrollingPlanner(induction, intrinsics,
                    KindRanges(calledMethods), expandedBodyBudget: 128),
                new Arrays.ElementIndexLocalFinder(new StackValueOriginAnalysis(), marks),
                new IntegerFoldFinder(new AddressTakenVariableFinder()),
                new Arrays.GroupGuardProver(KindRanges(calledMethods)),
                settings.LoopUnrolling == LoopUnrollingPolicy.Bounded),
            new ArrayAddressInductionRewriter(
                new ArrayAddressInductionWriter(new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new AddressTakenVariableFinder(), countedLoops,
                    new ArrayElementAccessFinder(new ValueStartFinder(new StackEffectResolver(calledMethods)),
                        new SequenceCounterIndexReader(), intrinsics),
                    new HeadAdvanceProver(),
                    new EntryLengthReadProver(), vectorLoopMethods),
                new NullChecks.NonNullReferenceFinder(graphBuilder, stackValidator,
                    NullChecks.ObjectNullCheckEliminatorFactory.Planner(dominance, calledMethods, intrinsics)),
                arrayBounds,
                settings.LoopStrengthReduction == LoopStrengthReductionPolicy.AddressInduction),
            _repeatedAccesses.Create(graphBuilder, stackValidator, dominance, calledMethods, fieldLoadEffects, marks, settings),
            Devirtualization.ExactReceiverDevirtualizerFactory.Create(calledMethods, dispatchTargets, calleeBodies, fields, graphBuilder, stackValidator,
                dominance, settings.Devirtualization == DevirtualizationPolicy.ExactType),
            new Allocations.UnusedAllocationEliminator(
                new Allocations.UnreadStoreRewriter(),
                new Allocations.UnusedPushRewriter(new Allocations.DroppedValueClassifier(calledMethods, finalizers,
                    new Allocations.PureConstructorClassifier(calleeBodies, calledMethods, initializationTriggers))),
                new NonFallthroughEntryFinder(),
                settings.AllocationElimination == AllocationEliminationPolicy.Unused),
            new RvaSpanLocalEliminator(
                new ControlTargetFinder(),
                new RvaSpans.RvaSpanDefinitionFinder(),
                new RvaSpans.RvaSpanUseFinder(new RvaSpans.RvaSpanFieldReader()),
                new RvaSpans.RvaSpanDominanceProver(graphBuilder, dominance),
                new RvaSpans.RvaSpanRewriter(new RvaSpans.RvaSpanFieldReader()),
                settings.StaticDataViewElimination == StaticDataViewEliminationPolicy.Conservative),
            new LaneStoringLocalAddressDereferenceFolder(
                new ByReferenceLocalForwarder(graphBuilder, stackValidator, joinedAddresses,
                    settings.AddressTakenValuePromotion != AddressTakenValuePromotionPolicy.Disabled),
                new VectorLocalLaneStoreRewriter(graphBuilder, stackValidator, vectorLoopMethods, vectorLanes,
                    new StackValueOriginAnalysis(), settings.AddressTakenValuePromotion != AddressTakenValuePromotionPolicy.Disabled),
                new LocalAddressDereferenceFolder(graphBuilder, stackValidator,
                    new AddressedVariableAccessMatcherRegistry(
                    [
                        new PrimitiveVariableAccessMatcher(),
                        new VectorVariableAccessMatcher(vectorLanes),
                        new ReferenceVariableAccessMatcher(),
                    ]),
                    new StackValueOriginAnalysis(), new AddressedVariableReader(slotTypes),
                    new NarrowingConversionSelector(),
                    settings.AddressTakenValuePromotion != AddressTakenValuePromotionPolicy.Disabled)),
            IdempotentLoopCollapserFactory.Create(graphBuilder, stackValidator, intrinsics,
                settings.IdempotentLoopCollapse == IdempotentLoopCollapsePolicy.CountedLoops),
            ArrayLoopIdiomRewriterFactory.Create(arrayLoopMethods, settings.ArrayLoopIdioms == ArrayLoopIdiomPolicy.Bulk),
            new ReductionLoopRewriter(calledMethods, arrayLoopMethods, spanLengths, settings.ArrayLoopIdioms == ArrayLoopIdiomPolicy.Bulk),
            new PureCallReuser(calledMethods, pureCalls, depths, new StackEffectResolver(calledMethods), new AddressTakenVariableFinder(), settings.PureCallReuse == PureCallReusePolicy.RepeatedArguments),
            LoopInvariantCallHoisterFactory.Create(calledMethods, pureCalls, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(),
                writtenSlots, settings.LoopVectorization == LoopVectorizationPolicy.CountedLoops),
            CreateElementwiseLoopVectorizer(vectorLoopMethods, calledMethods, pureCalls,
                settings.LoopVectorization == LoopVectorizationPolicy.CountedLoops),
            new LoopStoreForwarder(graphBuilder, stackValidator, new ControlFlowNaturalLoopAnalyzer(dominance), intrinsics,
                depths, settings.LoopStoreForwarding == LoopStoreForwardingPolicy.Elements),
            new ConditionalStoreMerger(fields, settings.ConditionalStoreMerging == ConditionalStoreMergingPolicy.SameFieldArms),
            FieldLoadReuserFactory.Create(graphBuilder, fieldLoadEffects, new FieldContainers(types, fields, slotTypes), fields,
                new FieldStoreOwnerFinder(new StackValueConsumerFinder(new StackEffectResolver(calledMethods))),
                new ExceptionalFlowFinder(),
                settings.FieldLoadReuse == FieldLoadReusePolicy.AvailableLoads),
            new QuotientReuser(graphBuilder, stackValidator, new Quotients.QuotientCandidateReader(),
                new Quotients.ReusableRemainderFinder(), new Quotients.QuotientReuseWriter(), settings.QuotientReuse == QuotientReusePolicy.AvailableQuotients),
            _integerChecks.Create(graphBuilder, stackValidator, calledMethods, intrinsics, settings),
            BeforeFieldInitEntryInitializerFactory.Create(graphBuilder, types, methods, staticAccesses, staticOwners,
                new EntryStaticAccessReader(staticAccesses),
                settings.StaticInitializationHoisting == StaticInitializationHoistingPolicy.MethodEntry),
            new EmptyFinallyRemover(settings.EmptyFinallyRemoval == EmptyFinallyRemovalPolicy.EmptyHandlers),
            new FinallyCloner(settings.FinallyCloningBudget, new RuntimeAsync.RuntimeAsyncInterruptedDropClassifier()),
            new TemporaryForwardingStructLocalScalarReplacer(
                new StructTemporaryForwarder(new StructTemporaryFinder(new LocalUseReader(), graphBuilder, stackValidator),
                    settings.StructScalarReplacement == StructScalarReplacementPolicy.FieldAccessedLocals),
                new ViewRetypingStructLocalScalarReplacer(
                    new StructViewLocalRetyper(graphBuilder, stackValidator, new StackValueOriginAnalysis(), intrinsics,
                        new StructViewLocalFinder(new StructViewUseReader(intrinsics), new PlainStructSizes(typeDefinitions, fields)),
                        settings.StructScalarReplacement == StructScalarReplacementPolicy.FieldAccessedLocals),
                    new NullableUnboxSplitter(new NullableUnboxExpander(nullableTypes, structShapes),
                        new StructLocalScalarReplacer(graphBuilder, stackValidator, new ControlFlowNaturalLoopAnalyzer(dominance),
                            structShapes, fields, nullableTypes, vectorLanes, new StructLocalJoinFinder(), new StructJoinSplitConstraint(), depths,
                            new ByReferenceAddressHolders(dominance), new StackValueOriginAnalysis(),
                            settings.StructScalarReplacement == StructScalarReplacementPolicy.FieldAccessedLocals)))),
            new Allocations.NonEscapingAllocationReplacer(graphBuilder, stackValidator, calleeBodies, calledMethods, types, fields,
                finalizers, initializationTriggers,
                new StackValueConsumerFinder(new StackEffectResolver(calledMethods)), new NonFallthroughEntryFinder(),
                settings.AllocationScalarReplacement == AllocationScalarReplacementPolicy.NonEscapingObjects),
            new WalkLoopUnroller(new CountedWalkFinder(calledMethods), vectorLoopMethods, new IntegerFoldFinder(new AddressTakenVariableFinder()), settings.LoopUnrolling == LoopUnrollingPolicy.Bounded),
            new ConstantTripLoopUnroller(settings.LoopUnrolling == LoopUnrollingPolicy.Bounded),
            new LoopInvariantHoisters(
                new LoopInvariantReadHoister(fieldLoadEffects, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(),
                    handlerInstructions, skippableInstructions, new LoopReadEffectSummarizer(new LoopExitFinder()),
                    new InvariantReadRunFinder(new InvariantRunReader(new FieldContainers(types, fields, slotTypes), fields, types),
                        new BlockEndStackEffectResolver(new StackEffectResolver(calledMethods))),
                    new HoistableReadSelector(new AnticipatedReadProver(), new LoopEntryProver(comparisons, slotTypes), fields),
                    slotTypes, new AddressTakenVariableFinder(), settings.FieldLoadReuse == FieldLoadReusePolicy.AvailableLoads),
                LoopInvariantExpressionHoisterFactory.Create(calledMethods, intrinsics, pureCalls, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()),
                    new RoslynLoopFinder(), handlerInstructions, skippableInstructions, writtenSlots,
                    settings.LoopInvariantExpressionHoisting == LoopInvariantExpressionHoistingPolicy.BranchingExpressions)),
            new ByRefLoopVersioners(
                ByRefLoopVersionerFactory.Create(intrinsics, vectorLoopMethods,
                    new ByRefLoopConditionReaders(
                        new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()), new RemainingCountConditionReader(CounterUpdateReaderFactory.Rising()),
                        new FallingCounterConditionReader(CounterUpdateReaderFactory.FallingFirst())),
                    settings.LoopVersionPlacement == LoopVersionPlacementPolicy.MethodTwin
                        ? new LoopTwinVersionFallback(new EffectFreeEntryPaths(graphBuilder, intrinsics))
                        : InFunctionLoopVersionFallback.Instance,
                    settings.ByRefNullCheckElimination == ByRefNullCheckEliminationPolicy.VersionedLoops),
                new PointerWalkVersioner(intrinsics, vectorLoopMethods,
                    settings.ByRefNullCheckElimination == ByRefNullCheckEliminationPolicy.VersionedLoops)),
            new AddressInductionRewriter(calledMethods, intrinsics, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new AddressTakenVariableFinder(),
                countedLoops, settings.LoopStrengthReduction == LoopStrengthReductionPolicy.AddressInduction),
            WholeLocalBlockCopyFolderFactory.Create(graphBuilder, stackValidator, calledMethods, typeDefinitions, fields,
                settings.AddressTakenValuePromotion != AddressTakenValuePromotionPolicy.Disabled),
            _constructedObjects.Create(graphBuilder, stackValidator, dominance, calledMethods, intrinsics, settings),
            _byRefNullChecks.Create(graphBuilder, stackValidator, dominance, calledMethods, intrinsics, settings, nativeIntegerSize),
            new RangeBranchRewriter(graphBuilder, stackValidator,
                KindRanges(calledMethods),
                new BranchDecider(new BranchNarrower()),
                new ThreeWayCompareTestFolder(graphBuilder, stackValidator, dominance,
                [
                    new SelectChainComparisonReader(),
                    new DifferenceComparisonReader(KindRanges(calledMethods)),
                ], new ThreeWayTests.ThreeWayTestReader(), new ThreeWayTests.ThreeWayTestDecider(comparisons)),
                new BranchValueThreader(graphBuilder, stackValidator, dominance,
                    new PureInstructionEffectReader(new ArgumentKindReader()), new BranchEntryCounter()),
                Constants.ConstantBranchFoldingFactory.Create(graphBuilder),
                settings.RangeBranchFolding == RangeBranchFoldingPolicy.ProvenRanges),
            // The loops whose bounds the array passes prove, and whose counters the by-reference versioners read, gain from it.
            new LoopArgumentLocalizer(settings.ArrayBoundsCheckElimination == ArrayBoundsCheckEliminationPolicy.Conservative ||
                settings.ByRefNullCheckElimination == ByRefNullCheckEliminationPolicy.VersionedLoops),
            new BlockLocalSlotSharer(new ShareableLocalFinder(), new BlockLocalAppearanceReader(graphBuilder),
                new BlockLocalSlotAssigner(), settings.LocalSlotSharing == LocalSlotSharingPolicy.BlockLocals),
            new MethodSpecializer([
                new ConstantVectorRewriter(new IntrinsicCallReader(calledMethods, intrinsics), new NonFallthroughEntryFinder()),
                new ConstantShuffleRewriter(
                    new ShuffleSiteFinder(new IntrinsicCallReader(calledMethods, intrinsics)),
                    new ConstantShuffleIndexFinder(
                        new AddressTakenLocalFinder(), new NonFallthroughEntryFinder(), new StoredVectorProducerFinder(graphBuilder, stackValidator)),
                    new ShuffleLaneComposer()),
                new LiteralStringLengthRewriter(graphBuilder, new StringLengthCallClassifier(calledMethods),
                    KnownLengthAnalyzerFactory.Create(stackValidator, calledMethods)),
                new KnownLengthMemmoveRewriter(graphBuilder, calledMethods, KnownLengthAnalyzerFactory.Create(stackValidator, calledMethods),
                    settings.SmallBlockOperations == SmallBlockOperationPolicy.Inline),
            ]),
            // A foreach over an enumerator whose fields the struct replacer left in locals counts as a counted loop, which
            // the same loop rules read.
            new NextIndexLoopNormalizer(new NonFallthroughEntryFinder(), settings.ArrayBoundsCheckElimination == ArrayBoundsCheckEliminationPolicy.Conservative ||
                settings.ByRefNullCheckElimination == ByRefNullCheckEliminationPolicy.VersionedLoops),
            InitializedStaticAccessProver.Create(graphBuilder, dominance, staticAccesses, staticOwners, settings),
            CreateLoopInvariantSlotVersioner(graphBuilder, stackValidator, dominance, calledMethods, intrinsics, vectorLoopMethods,
                settings, nativeIntegerSize, slotTypes),
            new DeadLoopEliminator(graphBuilder, stackValidator, dominance, new LoopNestForestBuilder(), effectClassifiers,
                new LoopEffectSummarizer(types, methods, staticOwners),
                new LoopFinishReaderFactory().Create(calledMethods), new InitializedLoopFinder(staticAccesses, staticOwners), new UniqueExitBlockFinder(), loopWrites,
                slotAccesses, new LoopMethodBuilder(), new CilSlotLivenessAnalyzer(new SlotAccessReader()), settings.DeadLoopDeletion == DeadLoopDeletionPolicy.FiniteLoops),
            new SelfTailCallLooper(graphBuilder, stackValidator, calledMethods,
                new FrameAddressEscapeDetector(new StackValueOriginAnalysis(), new FrameAddressUseClassifier()), new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader())),
                new UnchangedTailArgumentFinder(new StackEffectResolver(calledMethods)), intrinsics,
                settings.TailRecursionElimination == TailRecursionEliminationPolicy.SelfTailCalls),
            new DeadValueEliminator(graphBuilder, stackValidator, new StackValueOriginAnalysis(),
                new LiveInstructionMarker(effectClassifiers, slotAccesses, new CilSlotLivenessAnalyzer(new SlotAccessReader())),
                settings.DeadValueElimination == DeadValueEliminationPolicy.EffectFreeValues),
            new ConstructedLocalStoreFolder());
    }

    // Matching (the body parser, the lane selector), then rewriting (the prefixes).
    // Methods whose functions came out over an engine limit take no inlining; a compile without any keeps the
    // resolver as it is.
    // Ranges by stack kind alone, for the rules that run without the declared narrow types.
    private static IntegerRangeAnalysis KindRanges(ICalledMethodResolver calledMethods) =>
        IntegerRangeAnalysisFactory.Create(new StackEffectResolver(calledMethods), NoDeclaredValueRanges.Instance);

    private static IManagedInliningResolver InliningResolver(
        IManagedInliningResolver resolver, ImmutableHashSet<EntityKey>? excludedCallers) =>
        excludedCallers is null or { IsEmpty: true } ? resolver : new CallerExcludingInliningResolver(resolver, excludedCallers);

    // Loops copied behind a test of the slots they never change prove what the null-check proofs then prove, so the
    // copies are planned against the same proofs; each kind of slot is tested where its proof runs. The original runs in
    // the method's twin where the settings place loop versions so.
    private static LoopInvariantSlotVersioner CreateLoopInvariantSlotVersioner(
        IControlFlowGraphBuilder graphBuilder,
        ITypedStackValidator stackValidator,
        IControlFlowDominanceAnalyzer dominance,
        ICalledMethodResolver calledMethods,
        IRuntimeIntrinsicRegistry intrinsics,
        IVectorLoopMethodResolver vectorLoopMethods,
        WasmOptimizationSettings settings,
        int nativeIntegerSize,
        ISlotDeclaredTypeReader slotTypes)
    {
        var objects = settings.NewObjectNullCheckElimination != NewObjectNullCheckEliminationPolicy.Disabled;
        var addresses = settings.ByRefNullCheckElimination == ByRefNullCheckEliminationPolicy.VersionedLoops;
        // Element accesses at a counted loop's counter plus a constant, where the bounds proof runs: their ranges join the
        // slots' test, with the count-down and inclusive conditions for loops over arrays besides the span readers'.
        var ranges = settings.ArrayBoundsCheckElimination == ArrayBoundsCheckEliminationPolicy.Conservative
            ? new Arrays.LoopElementRangePlanner(new StackValueOriginAnalysis(),
                new Arrays.CountedElementAccessFinder(new Arrays.CountedIndexReader(),
                    new Arrays.SlotArrayElementTypeReader(slotTypes)),
                Arrays.ArrayBoundsCheckEliminatorFactory.Planner(dominance, intrinsics),
                new ByRefLoopConditionReaders(new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()),
                    new InclusiveCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()),
                    new DescendingCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.FallingBeforeCondition()), new FallingCounterConditionReader(CounterUpdateReaderFactory.FallingFirst())),
                new Arrays.ElementRangeTestWriter(), new Arrays.ElementIndexMarker(vectorLoopMethods), new AddressTakenVariableFinder(), new BranchTargetFinder())
            : null;
        return new LoopInvariantSlotVersioner(graphBuilder, stackValidator,
            new HeldLoopPlanKeeper(LoopInvariantSlotPlannerFactory.Create(dominance, new StackValueOriginAnalysis(),
                new NullChecks.ObjectReferenceAccesses(calledMethods, intrinsics), slotTypes,
                objects ? NullChecks.ObjectNullCheckEliminatorFactory.Planner(dominance, calledMethods, intrinsics) : null,
                addresses
                    ? NullChecks.ByRefNullCheckPlannerFactory.Create(dominance, new StackEffectResolver(calledMethods), calledMethods, intrinsics,
                        KindRanges(calledMethods), Arrays.ArrayIndexBoundsAnalysisFactory.Create(new StackEffectResolver(calledMethods)),
                        nativeIntegerSize)
                    : null,
                ranges,
                ArrayLoopVersioner.LoopInstructionBudget)),
            settings.LoopVersionPlacement == LoopVersionPlacementPolicy.MethodTwin
                ? new LoopTwinVersionFallback(new EffectFreeEntryPaths(graphBuilder, intrinsics))
                : InFunctionLoopVersionFallback.Instance,
            vectorLoopMethods,
            objects || addresses || ranges is not null);
    }

    private static ElementwiseLoopVectorizer CreateElementwiseLoopVectorizer(
        IVectorLoopMethodResolver vectorLoopMethods,
        ICalledMethodResolver calledMethods,
        IPureMathCallClassifier pureCalls,
        bool enabled)
    {
        var parser = new ElementwiseBodyParser(calledMethods, pureCalls);
        return new ElementwiseLoopVectorizer(
            new ElementwiseLoopMatcher(parser, new ElementwiseLaneSelector(new ElementwiseLaneSupportDecider(), new ElementwiseHazardFinder())),
            new ElementwiseWalkMatcher(parser, new ElementwiseLaneSupportDecider()),
            new ElementwiseLoopPrefixEmitter(vectorLoopMethods, new ElementwiseHazardFinder()),
            new ElementwiseWalkPrefixEmitter(vectorLoopMethods),
            new CountedWalkFinder(calledMethods),
            enabled);
    }
}
