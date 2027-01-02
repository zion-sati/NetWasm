// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Analysis.Inlining.GrowingRecursion;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.Analysis.RepeatedTests;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.AddressTakenValues.ArgumentLoads;
using NetWasm.Compiler.Analysis.CalleeAnswers;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.DeadValues;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Analysis.Loops.RareBlocks;

namespace NetWasm.Compiler.Analysis;

internal sealed class ManagedMethodOptimizerFactory(
    ITypedStackValidatorFactory stackValidators,
    IControlFlowGraphBuilderFactory graphBuilders,
    Arrays.IArrayBoundsCheckEliminatorFactory arrayBounds,
    Arrays.IRepeatedArrayAccessEliminatorFactory repeatedAccesses,
    NullChecks.IObjectNullCheckEliminatorFactory constructedObjects,
    NullChecks.IByRefNullCheckEliminatorFactory byRefNullChecks,
    IIntegerCheckEliminatorFactory integerChecks,
    INonThrowingInstructionClassifier handledCode) : IManagedMethodOptimizerFactory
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
    // What cannot throw into a handler of the program's.
    private readonly INonThrowingInstructionClassifier _handledCode = handledCode ??
        throw new ArgumentNullException(nameof(handledCode));

    public IManagedMethodOptimizer Create(
        IMethodBodyReader methodBodies,
        ITypeRepository types,
        IFieldRepository fields,
        IMethodRepository methods,
        IMethodSpecializer specializer,
        ICalledMethodResolver calledMethods,
        IRuntimeIntrinsicRegistry intrinsics,
        IRunningBodyClassifier runningBodies,
        IMethodSpecializer constantCallFolding,
        IDispatchTargetResolver dispatchTargets,
        IFinalizerResolver finalizers,
        ITypeDefinitionResolver typeDefinitions,
        IArrayLoopMethodResolver arrayLoopMethods,
        ISpanLengthResolver spanLengths,
        IVectorLoopMethodResolver vectorLoopMethods,
        IStaticAccessInitializerClassifier staticInitializers,
        Fusion.IObjectCreationMethodResolver objectCreations,
        ReturnedArguments.IReturnedValueMembersResolver returnedValues,
        IDelegateMethodClassifier delegateMethods,
        WasmOptimizationSettings settings,
        int nativeIntegerSize,
        ImmutableHashSet<EntityKey>? inliningExcludedCallers = null,
        IMembership<(string Caller, string Callee)>? programInlining = null,
        IMethodRewriteRule[]? heldValues = null,
        bool computesLoopFinalValues = false,
        Constants.INonNullBodyFlow? nonNull = null,
        IMethodRewriteRule? unusedCachedDelegates = null,
        Fusion.Guards.ClassTestChoices? classTests = null,
        bool throws = true)
    {
        ArgumentNullException.ThrowIfNull(methodBodies);
        ArgumentNullException.ThrowIfNull(types);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(specializer);
        ArgumentNullException.ThrowIfNull(calledMethods);
        ArgumentNullException.ThrowIfNull(intrinsics);
        ArgumentNullException.ThrowIfNull(runningBodies);
        ArgumentNullException.ThrowIfNull(constantCallFolding);
        ArgumentNullException.ThrowIfNull(dispatchTargets);
        ArgumentNullException.ThrowIfNull(finalizers);
        ArgumentNullException.ThrowIfNull(typeDefinitions);
        ArgumentNullException.ThrowIfNull(arrayLoopMethods);
        ArgumentNullException.ThrowIfNull(spanLengths);
        ArgumentNullException.ThrowIfNull(vectorLoopMethods);
        ArgumentNullException.ThrowIfNull(staticInitializers);
        ArgumentNullException.ThrowIfNull(objectCreations);
        ArgumentNullException.ThrowIfNull(returnedValues);
        ArgumentNullException.ThrowIfNull(delegateMethods);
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
        var fieldStorage = new FieldStorageClassifier();
        var declaringTypes = new FieldDeclaringTypeReader(types, fields);
        var fieldContainers = new FieldContainers(declaringTypes, slotTypes);
        var fieldLoadEffects = new FieldLoadEffectsFactory(calledMethods, new PureAddressCallClassifier(pureCalls, intrinsics), marks, fields, fieldStorage,
            new FieldStorePlaceFinder(declaringTypes, new AddressedTypeReader(fields, slotTypes), new NonFallthroughEntryFinder(),
                new StackValueConsumerFinder(new StackValueTakerFinder(new StackEffectResolver(calledMethods)))),
            staticInitializers, slotTypes, new AddressTakenVariableFinder());
        var handlerInstructions = new HandlerInstructionFinder();
        var writtenSlots = new WrittenSlotFinder();
        var skippableInstructions = new SkippableLoopInstructionFinder(new LoopExitFinder());
        // The step and the test are copied, so rare blocks move only where loops are unrolled, trading size for speed.
        var movesRareBlocks = settings.LoopStoreForwarding != LoopStoreForwardingPolicy.Disabled && settings.LoopUnrolling == LoopUnrollingPolicy.Bounded;
        var objectLoops = RareBlockLoopFinderFactory.CreateForObjects(skippableInstructions);
        var loopFieldWriter = new LoopFieldWriter(depths);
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
        var constantGetters = new Allocations.ConstantGetterReader(calleeBodies, runningBodies, initializationTriggers);
        var accessors = new SimpleValueTypeAccessorCanonicalizer(
            calleeBodies,
            calledMethods,
            new FieldAccessors.FieldAccessorReader(fields),
            settings.AddressTakenValuePromotion,
            initializationTriggers);
        var vectorLanes = new VectorLaneFields(fields, typeDefinitions);
        var joinedAddresses = new JoinedLocalAddressesFactory(
            new MethodBodyValueOriginAnalysis(graphBuilder, stackValidator, new StackValueOriginAnalysis()));
        var structShapes = new StructSplitShapes(typeDefinitions, fields);
        var nullableTypes = new Core.Types.NullableTypeResolver();
        // What the inliner puts in a caller: a callee's specialized body.
        var inlinedBodies = new AccessorCanonicalizingMethodSpecializer(specializer, accessors);
        var selfTailCalls = new SelfTailCallFinder(calledMethods);
        var copies = new InlineChainCopyCounter(new GrownCopyDetector(
            new InstantiationGrowthDetector(),
            new CachedBuiltDefinitionReader(new ReachedBuiltDefinitionReader(new CachedBuiltDefinitionReader(new BuiltDefinitionReader(calleeBodies))))));
        IManagedInliningResolver Resolver(ProtectedMethodInliningPolicy protectedMethods) => InliningResolver(new ManagedInliningResolver(
            calleeBodies,
            inlinedBodies,
            calledMethods,
            new ManagedInliningBodyValidator(
                graphBuilder,
                stackValidator),
            settings.ManagedMethodInlining,
            initializationTriggers,
            intrinsics,
            joinedAddresses,
            copies,
            selfTailCalls,
            new CompilerHandledCallClassifier(intrinsics),
            new InPlaceReceiverDecider(),
            new LocalAddressArgumentFinder(),
            new Inlining.ReceiverDereferences.ConstructorDereferenceDecider(),
            new Inlining.ReceiverDereferences.ReceiverCheckKeeper(calledMethods, intrinsics),
            ManagedInliningResolver.SmallBodyInstructionLimit,
            ManagedInliningResolver.LeafBodyInstructionLimit,
            ManagedInliningResolver.LoopBodyInstructionLimit,
            ManagedInliningResolver.LeafBodyILBytes,
            programInlining,
            protectedMethods == ProtectedMethodInliningPolicy.Enabled
                ? new Inlining.ProtectedCallees.ProtectedCalleeClassifier() : null), inliningExcludedCallers);
        var structFieldUses = StructFieldUseReaderFactory.Create(graphBuilder, calledMethods, fields, typeDefinitions);
        var keptAddresses = new CalleeKeptAddressReader(new SpreadingAnswerReader<PassedAddress>(
            new KeptArgumentReader(new CalleeFacts.DirectCallCalleeBodyReader(calleeBodies, specializer), intrinsics, structFieldUses, new ArgumentTypeReader())));
        var addressLifetimes = CallAddressLifetimeReaderFactory.Create(
            calleeBodies, intrinsics, graphBuilder, stackValidator, calledMethods, fields, typeDefinitions);
        var passedAddresses = new PassedAddressResolver(keptAddresses,
            addressLifetimes,
            new ArgumentTypeReader());
        var lentAddresses = new PassedAddressLifetimeReader(keptAddresses, addressLifetimes);
        ILoopStoreForwarder FieldLocalizer(
            ILoopFieldOwnerFinder owners, CilOperation source, CilOperation push, ILoopFieldSelector selector, bool enabled) =>
            LoopFieldLocalizerFactory.Create(graphBuilder, stackValidator, structFieldUses, passedAddresses, owners, source, push, types, fields,
                new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(), handlerInstructions, skippableInstructions,
                selector, loopFieldWriter, enabled);
        IManagedMethodInliner Inliner(IManagedInliningResolver resolver) => ManagedMethodInlinerFactory.Create(
            resolver,
            new TerminalContinuationInliningPlanner(
                new TerminalCallSiteChecker(), new TerminalSuffixReader(), new SuffixBranchChecker()),
            joinedAddresses,
            fields,
            new HeldLocalFinder(structFieldUses, passedAddresses));
        var inliningResolver = Resolver(settings.ProtectedMethodInlining);
        var inliner = Inliner(inliningResolver);
        // A call the fusion planned is worth taking with its callee's protected regions, as a foreach's.
        var plannedResolver = new Inlining.ProtectedCallees.PlannedCallInliningResolver(
            Resolver(ProtectedMethodInliningPolicy.Enabled), inliningResolver);
        var objects = Allocations.NonEscapingAllocationReplacerFactory.Create(graphBuilder, stackValidator, calleeBodies, keptAddresses,
            calledMethods, types, fields, typeDefinitions, finalizers, initializationTriggers, constantGetters,
            settings.AllocationScalarReplacement == AllocationScalarReplacementPolicy.NonEscapingObjects);
        var passedStructs = new PassedStructReader(slotTypes, structShapes);
        var movableStructs = new MovableStructLoadFinder(new UnwrittenLoadFinder(), passedStructs);
        var knownLengthCalls = new KnownLengthCallFinder(graphBuilder, calledMethods, KnownLengthAnalyzerFactory.Create(stackValidator, calledMethods));
        var loopConditions = new ByRefLoopConditionReaders(
            new BoundedCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()), new RemainingCountConditionReader(CounterUpdateReaderFactory.Rising()),
            new InclusiveCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.Rising()),
            new DescendingCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.FallingBeforeCondition()),
            new FallingCounterConditionReader(CounterUpdateReaderFactory.FallingFirst()));
        ILoopVersionFallback versionFallback = settings.LoopVersionPlacement == LoopVersionPlacementPolicy.MethodTwin
            ? new LoopTwinVersionFallback(new EffectFreeEntryPaths(graphBuilder, intrinsics), new HeldValueCounter(graphBuilder, stackValidator))
            : InFunctionLoopVersionFallback.Instance;
        var versionedLoops = settings.ByRefNullCheckElimination == ByRefNullCheckEliminationPolicy.VersionedLoops;
        var addressFolder = new LocalAddressDereferenceFolder(graphBuilder, stackValidator,
            new AddressedVariableAccessMatcherRegistry(
            [
                new PrimitiveVariableAccessMatcher(),
                new VectorVariableAccessMatcher(vectorLanes),
                new ReferenceVariableAccessMatcher(),
            ]),
            new StackValueOriginAnalysis(), new AddressedVariableReader(slotTypes),
            new NarrowingConversionSelector(),
            settings.AddressTakenValuePromotion != AddressTakenValuePromotionPolicy.Disabled);
        IDeadLoopEliminator deadLoops = new DeadLoopEliminator(graphBuilder, stackValidator, dominance, new LoopNestForestBuilder(), effectClassifiers,
            new LoopEffectSummarizer(types, methods, staticOwners),
            new LoopFinishReaderFactory().Create(calledMethods), new InitializedLoopFinder(staticAccesses, staticOwners), new UniqueExitBlockFinder(), loopWrites,
            slotAccesses, new LoopMethodBuilder(), new CilSlotLivenessAnalyzer(new SlotAccessReader()), settings.DeadLoopDeletion == DeadLoopDeletionPolicy.FiniteLoops);
        if (computesLoopFinalValues && settings.DeadLoopDeletion == DeadLoopDeletionPolicy.FiniteLoops)
        {
            deadLoops = new Loops.FinalValues.FinalValueLoopEliminator(deadLoops, graphBuilder, stackValidator, dominance,
                new LoopNestForestBuilder(), new LoopMethodBuilder(), new UniqueExitBlockFinder(), slotAccesses,
                new CilSlotLivenessAnalyzer(slotAccesses), new Loops.FinalValues.LoopIterationReader(slotAccesses, slotTypes),
                new Loops.FinalValues.LoopFinalValuePlanner(new LoopExitTestReader(new OperandPairReader(new IntegerConstantReader())), slotAccesses,
                    new Loops.FinalValues.LoopEntryConstantReader(slotAccesses)),
                new Loops.FinalValues.LoopFinalValueWriter());
        }
        var droppedPushes = new Allocations.DroppedPushFinder(new Allocations.DroppedValueClassifier(calledMethods, finalizers,
            new Allocations.PureConstructorClassifier(calleeBodies, calledMethods, initializationTriggers, constantGetters)));
        IMethodSpecializer unusedValues = new Allocations.UnusedAllocationEliminator(
            new Allocations.UnreadStoreRewriter(),
            new Allocations.UnusedPushRewriter(droppedPushes),
            new Allocations.UnusedConstructionRewriter(droppedPushes, new NonFallthroughEntryFinder()),
            new NonFallthroughEntryFinder(),
            settings.AllocationElimination == AllocationEliminationPolicy.Unused);
        var nonNullValues = nonNull ?? NonNullBodyFlowFactory.Create(graphBuilder, stackValidator, calledMethods);
        if (unusedCachedDelegates is not null && settings.AllocationElimination == AllocationEliminationPolicy.Unused)
        {
            // A delegate dropped leaves its target unused.
            unusedValues = new MethodSpecializer([unusedValues, new Delegates.UnusedDelegateRule(calledMethods, delegateMethods, new NonFallthroughEntryFinder(),
                nonNullValues), unusedCachedDelegates, unusedValues]);
        }
        var deadValues = new DeadValueEliminator(graphBuilder, stackValidator, new StackValueOriginAnalysis(),
            new LiveInstructionMarker(effectClassifiers, slotAccesses, new CilSlotLivenessAnalyzer(new SlotAccessReader())),
            settings.DeadValueElimination == DeadValueEliminationPolicy.EffectFreeValues);
        var delegateTargets = new DelegateTargets.DelegateTargetLoadFinder(types, fields, new BranchTargetFinder(), graphBuilder, stackValidator);
        var quiet = new NonThrowingInstructionClassifier();
        var removesFinallies = settings.EmptyFinallyRemoval == EmptyFinallyRemovalPolicy.EmptyHandlers;
        var unreachedHandlers = new UnreachedHandlerFinder(throws ? _handledCode : new NothingThrows());
        var emptyFinallies = new EmptyFinallyRemover(removesFinallies, unreachedHandlers, new ExceptionRegionRemover());
        // A handler that only tests or moves what nothing else reads, as the one left where an enumerator held as an object became
        // a local, is empty first.
        IMethodRewriteRule quietFinallies = removesFinallies
            ? new MethodRewriteSequence([new StateThreading.Entries.QuietHandlerRemover(new StateThreading.Entries.QuietHandlerFinder(quiet)), emptyFinallies])
            : emptyFinallies;
        var iterationLimits = new IterationLimitReaderFactory(graphBuilder, stackValidator, new ComparedValueRangesFactory(
                // A length less the elements of a vector is no lower than what was taken off.
                IntegerRangeAnalysisFactory.Create(new StackEffectResolver(calledMethods), ArrayLengthRanges.Instance)),
            new NonFallthroughEntryFinder(), new AddressTakenVariableFinder());
        var rangeBranches = new RangeBranchRewriter(graphBuilder, stackValidator,
            KindRanges(calledMethods),
            new BranchDecider(new BranchNarrower()),
            ThreeWayTests.ThreeWayTestRulesFactory.Create(graphBuilder, stackValidator, dominance,
            [
                new SelectChainComparisonReader(),
                new DifferenceComparisonReader(KindRanges(calledMethods)),
            ], comparisons),
            new MethodRewriteSequence(
            [
                new BranchValueThreader(graphBuilder, stackValidator, dominance,
                    new PureInstructionEffectReader(new ArgumentKindReader()), new BranchEntryCounter()),
                .. settings.LocalStateThreadingGrowth is { } growth
                    ? [StateThreading.LocalStateThreaderFactory.Create(graphBuilder, dominance, calledMethods, growth,
                        new StateThreading.HandledLocalFinder(new StateThreading.HandlerCodeReader()), new StateThreading.NoCountingStores())]
                    : Array.Empty<IMethodRewriteRule>(),
                new RepeatedTestRewriter(graphBuilder, stackValidator, new BlockTestReader(new BranchOrderReader()), new TestImplication(),
                    writtenSlots, new AddressTakenVariableFinder()),
            ]),
            Constants.ConstantBranchFoldingFactory.Create(graphBuilder),
            settings.RangeBranchFolding == RangeBranchFoldingPolicy.ProvenRanges);
        var enumeratorLoops = Loops.EnumeratorLoopRulesFactory.Create(graphBuilder, stackValidator, calledMethods, rangeBranches,
            [
                new Allocations.UnreachedStoreRewriter(graphBuilder, new ReachingStores(StoredSlots.Locals), new AddressTakenVariableFinder()),
                unusedValues,
                new PoppedValueRule(deadValues),
            ],
            settings.ArrayBoundsCheckElimination == ArrayBoundsCheckEliminationPolicy.Conservative ||
                settings.ByRefNullCheckElimination == ByRefNullCheckEliminationPolicy.VersionedLoops);
        return new ManagedMethodOptimizationPipeline(
            Fusion.FusionRoundsFactory.Create(
                new InliningRounds(
                    staticDataViews,
                    constantCallFolding,
                    inliner,
                    graphBuilder,
                    stackValidator,
                    accessors,
                    Devirtualization.ExactReceiverDevirtualizerFactory.Create(calledMethods, dispatchTargets, calleeBodies, fields, graphBuilder, stackValidator,
                        dominance, slotTypes, settings.Devirtualization == DevirtualizationPolicy.ExactType),
                    new ReductionLoopRewriter(calledMethods, arrayLoopMethods, spanLengths, new IntCounterStepReader(), settings.ArrayLoopIdioms == ArrayLoopIdiomPolicy.Bulk),
                    new PureCallReuser(calledMethods, pureCalls, depths, new StackEffectResolver(calledMethods), new AddressTakenVariableFinder(), settings.PureCallReuse == PureCallReusePolicy.RepeatedArguments),
                    LoopInvariantCallHoisterFactory.Create(calledMethods, pureCalls, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(),
                        writtenSlots, settings.LoopVectorization == LoopVectorizationPolicy.CountedLoops),
                    new ConstructedLocalStoreFolder(),
                    new NamedLocals.UnusedLocalDropper(new NamedLocals.NamedLocalFinder(), new NamedLocals.LocalRenumberer())),
                Inliner(plannedResolver),
                plannedResolver,
                objects,
                graphBuilder,
                stackValidator,
                dominance,
                calleeBodies,
                keptAddresses,
                // As a callee stands in its caller once the rounds are done: what it makes may depend on a call with a constant result,
                // as in Order, which asks for its elements' type.
                new MethodSpecializer([inlinedBodies, constantCallFolding]),
                calledMethods,
                dispatchTargets,
                delegateMethods,
                types,
                fields,
                typeDefinitions,
                finalizers,
                initializationTriggers,
                constantGetters,
                objectCreations,
                [.. heldValues ?? [], unusedValues],
                settings.LocalStateThreadingGrowth is not null
                    ? Fusion.FusedBodyRulesFactory.Create(graphBuilder, stackValidator, dominance, calledMethods, unusedValues, emptyFinallies, quiet,
                        settings.FusedStateThreadingGrowth)
                    : [[]],
                addressFolder,
                nonNullValues,
                settings.ObjectFusionBudget,
                settings.ObjectFusionTrialBudget,
                settings.ManagedMethodInlining == ManagedMethodInliningPolicy.Loops,
                classTests),
            new MethodSpecializer(
            [
                new ConstantCallFoldingRule(
                    new UnfoldedKnownConstantRewriter(intrinsics,
                        settings.ConstantCallFolding == ConstantCallFoldingPolicy.Conservative),
                    new MethodSpecializer([ConstantBranchFoldingFactory.Create(graphBuilder)])),
            ]),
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
            new MethodSpecializer(
            [
                unusedValues,
                new PoppedValueRule(deadValues),
                new DelegateTargets.DelegateTargetHoister(delegateTargets, new CilSlotLivenessAnalyzer(slotAccesses),
                    settings.FieldLoadReuse == FieldLoadReusePolicy.AvailableLoads),
            ]),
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
                addressFolder),
            IdempotentLoopCollapserFactory.Create(graphBuilder, stackValidator, intrinsics,
                settings.IdempotentLoopCollapse == IdempotentLoopCollapsePolicy.CountedLoops),
            ArrayLoopIdiomRewriterFactory.Create(arrayLoopMethods, settings.ArrayLoopIdioms == ArrayLoopIdiomPolicy.Bulk),
            new NestVersioningLoopVectorizer(
                new ByRefLoopVersioners(ByRefLoopVersionerFactory.CreateForNests(intrinsics, vectorLoopMethods, loopConditions, versionFallback, versionedLoops)),
                new LoopVectorizerSequence(
                    CreateElementwiseLoopVectorizer(vectorLoopMethods, calledMethods, pureCalls, iterationLimits,
                        settings.LoopVectorization == LoopVectorizationPolicy.CountedLoops),
                    Loops.Conditional.ConditionalLoopVectorizerFactory.Create(vectorLoopMethods, calledMethods, pureCalls, iterationLimits, fields,
                        settings.ConditionalLoopVectorization == ConditionalLoopVectorizationPolicy.Conditions))),
            new LoopStoreForwarders(
                FieldLocalizer(new AddressedStructFinder(), CilOperation.LoadLocalAddress, CilOperation.LoadLocalAddress, EveryLoopFieldSelector.Instance,
                    settings.LoopStoreForwarding != LoopStoreForwardingPolicy.Disabled),
                FieldLocalizer(new LoopObjectFinder(calledMethods, keptAddresses, graphBuilder, dominance), CilOperation.NewObject, CilOperation.LoadLocal,
                    new MovedLoopFieldSelector(loopFieldWriter, objectLoops), movesRareBlocks),
                new LoopStoreForwarder(graphBuilder, stackValidator, new ControlFlowNaturalLoopAnalyzer(dominance), intrinsics,
                    depths, settings.LoopStoreForwarding != LoopStoreForwardingPolicy.Disabled)),
            RareBlockOutlinerFactory.Create(graphBuilder, stackValidator, intrinsics, vectorLoopMethods, objectLoops, CilOperation.LoadLocal, movesRareBlocks),
            RareBlockOutlinerFactory.Create(graphBuilder, stackValidator, intrinsics, vectorLoopMethods,
                RareBlockLoopFinderFactory.CreateForStructs(skippableInstructions), CilOperation.LoadLocalAddress, movesRareBlocks),
            new ConditionalStoreMerger(fields, settings.ConditionalStoreMerging == ConditionalStoreMergingPolicy.SameFieldArms),
            FieldLoadReuserFactory.Create(graphBuilder, fieldLoadEffects, new FieldLoadKeyReader(fieldContainers, fieldStorage), fields,
                new FieldStoreOwnerFinder(new StackValueConsumerFinder(new StackValueTakerFinder(new StackEffectResolver(calledMethods)))),
                new ExceptionalFlowFinder(),
                settings.FieldLoadReuse == FieldLoadReusePolicy.AvailableLoads),
            new QuotientReuser(graphBuilder, stackValidator, new Quotients.QuotientCandidateReader(),
                new Quotients.ReusableRemainderFinder(), new Quotients.QuotientReuseWriter(), settings.QuotientReuse == QuotientReusePolicy.AvailableQuotients),
            // Conditions are merged and values selected by the same setting, which decides how a pair of comparisons reads.
            new MethodSpecializer(settings.ConditionalSelects == ConditionalSelectPolicy.Enabled
                ? [new RangeTests.RangeTestRewriter(new RangeTests.RangeTestReader(
                    new RangeTests.SlotRangeReader(new IntegerConstantReader(), new ArgumentKindReader())), new BranchEntryCounter(),
                    new TypeSwitches.BodyProofCarrier())]
                : []),
            _integerChecks.Create(graphBuilder, stackValidator, calledMethods, intrinsics, settings),
            BeforeFieldInitEntryInitializerFactory.Create(graphBuilder, types, methods, staticAccesses, staticOwners,
                new EntryStaticAccessReader(staticAccesses),
                settings.StaticInitializationHoisting == StaticInitializationHoistingPolicy.MethodEntry),
            quietFinallies,
            new UnreachedFaultFinallyCloner(
                new FinallyCloner(settings.FinallyCloningBudget, new RuntimeAsync.RuntimeAsyncInterruptedDropClassifier(), new ReturnTailReader()),
                unreachedHandlers, new ExceptionRegionRemover()),
            ReturnedArguments.ReturnedArgumentReplacerFactory.Create(new HandlerRemovingStructLocalScalarReplacer(
                new ReturningStructLocalScalarReplacer(new TemporaryForwardingStructLocalScalarReplacer(
                    new StructTemporaryForwarder(new StructTemporaryFinder(new LocalUseReader(), graphBuilder, stackValidator),
                        settings.StructScalarReplacement == StructScalarReplacementPolicy.FieldAccessedLocals),
                    new ArgumentLoadingStructLocalScalarReplacer(graphBuilder, stackValidator, new StackValueOriginAnalysis(),
                        new WaitingStructDetector(slotTypes),
                        new JoinedStructKeeper(new NonFallthroughEntryFinder(), new StructLocalJoinFinder(), passedStructs),
                        new ComputedArgumentKeeper(new NonFallthroughEntryFinder(), movableStructs, new LastPushFinder()),
                        new WaitingStructLoadFinder(new NonFallthroughEntryFinder(), movableStructs, new LastPushFinder()),
                    new ViewRetypingStructLocalScalarReplacer(
                        new StructViewLocalRetyper(graphBuilder, stackValidator, new StackValueOriginAnalysis(), intrinsics,
                            new StructViewLocalFinder(new StructViewUseReader(intrinsics), new PlainStructSizes(typeDefinitions, fields)),
                            settings.StructScalarReplacement == StructScalarReplacementPolicy.FieldAccessedLocals),
                        new NullableUnboxSplitter(new NullableUnboxExpander(nullableTypes, structShapes),
                            new StructLocalScalarReplacer(graphBuilder, stackValidator, new ControlFlowNaturalLoopAnalyzer(dominance),
                                structShapes, fields, nullableTypes, vectorLanes, new StructLocalJoinFinder(), new StructJoinSplitConstraint(), depths,
                                new ByReferenceAddressHolders(dominance), new StackValueOriginAnalysis(), new CompilerHandledCallClassifier(intrinsics),
                                settings.StructScalarReplacement == StructScalarReplacementPolicy.FieldAccessedLocals))),
                        settings.StructScalarReplacement == StructScalarReplacementPolicy.FieldAccessedLocals)), new SharedReturnEpilogueRewriter()),
                new MethodSpecializer(
                [
                    // A field cleared through its address is a store once it is a local's.
                    addressFolder,
                    new Allocations.UnreachedStoreRewriter(graphBuilder, new ReachingStores(StoredSlots.Locals), new AddressTakenVariableFinder()),
                    quietFinallies,
                ])), settings.AddressTakenValuePromotion, graphBuilder, stackValidator, calledMethods, intrinsics, calleeBodies, lentAddresses,
                structShapes, slotTypes, returnedValues),
            objects,
            new WalkLoopUnroller(new CountedWalkFinder(calledMethods), vectorLoopMethods, new IntegerFoldFinder(new AddressTakenVariableFinder()), settings.LoopUnrolling == LoopUnrollingPolicy.Bounded),
            new ConstantTripLoopUnroller(new IntCounterStepReader(), settings.LoopUnrolling == LoopUnrollingPolicy.Bounded),
            new LoopInvariantHoisters(
                new LoopSlotCopyRewriter(new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(),
                    new AddressTakenVariableFinder(), new LoopSlotCopyFinder(slotTypes), settings.FieldLoadReuse == FieldLoadReusePolicy.AvailableLoads),
                new LoopInvariantReadHoister(fieldLoadEffects, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(),
                    handlerInstructions, skippableInstructions, new LoopReadEffectSummarizer(new LoopExitFinder()),
                    new InvariantReadRunFinder(new InvariantRunReader(fieldContainers, fieldStorage, fields, types),
                        new BlockEndStackEffectResolver(new StackEffectResolver(calledMethods))),
                    new HoistableReadSelector(new AnticipatedReadProver(), new LoopEntryProver(comparisons, slotTypes), fields),
                    slotTypes, new AddressTakenVariableFinder(), new DelegateTargets.EntryDelegateTargetReader(delegateTargets), settings.FieldLoadReuse == FieldLoadReusePolicy.AvailableLoads),
                LoopInvariantExpressionHoisterFactory.Create(calledMethods, intrinsics, pureCalls, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()),
                    new RoslynLoopFinder(), handlerInstructions, skippableInstructions, writtenSlots,
                    settings.LoopInvariantExpressionHoisting == LoopInvariantExpressionHoistingPolicy.BranchingExpressions)),
            new ByRefLoopVersioners(
                ByRefLoopVersionerFactory.Create(intrinsics, vectorLoopMethods, loopConditions, versionFallback, versionedLoops),
                new PointerWalkVersioner(intrinsics, vectorLoopMethods, types, fields, versionedLoops)),
            new AddressInductionRewriter(calledMethods, intrinsics, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new AddressTakenVariableFinder(),
                countedLoops, settings.LoopStrengthReduction == LoopStrengthReductionPolicy.AddressInduction),
            WholeLocalBlockCopyFolderFactory.Create(graphBuilder, stackValidator, calledMethods, typeDefinitions, fields,
                settings.AddressTakenValuePromotion != AddressTakenValuePromotionPolicy.Disabled),
            _constructedObjects.Create(graphBuilder, stackValidator, dominance, calledMethods, intrinsics, settings),
            _byRefNullChecks.Create(graphBuilder, stackValidator, dominance, calledMethods, intrinsics, settings, nativeIntegerSize),
            rangeBranches,
            // The loops whose bounds the array passes prove, and whose counters the by-reference versioners read, gain from it.
            new LoopArgumentLocalizer(settings.ArrayBoundsCheckElimination == ArrayBoundsCheckEliminationPolicy.Conservative ||
                settings.ByRefNullCheckElimination == ByRefNullCheckEliminationPolicy.VersionedLoops),
            new BlockLocalSlotSharer(new ShareableLocalFinder(), new BlockLocalAppearanceReader(graphBuilder),
                new BlockLocalSlotAssigner(), new NamedLocals.LocalRenumberer(), settings.LocalSlotSharing == LocalSlotSharingPolicy.BlockLocals),
            new MethodSpecializer([
                new ConstantVectorRewriter(new IntrinsicCallReader(calledMethods, intrinsics), new NonFallthroughEntryFinder()),
                new ConstantVectorArithmeticRewriter(
                    new ConstantVectorFolder(new IntrinsicCallReader(calledMethods, intrinsics)), new NonFallthroughEntryFinder()),
                CreateConstantShuffleRewriter(graphBuilder, stackValidator,
                    new ShuffleSiteFinder(new IntrinsicCallReader(calledMethods, intrinsics)),
                    new OneVectorShuffleReplacer(new ShuffleLaneComposer())),
                CreateConstantShuffleRewriter(graphBuilder, stackValidator,
                    new VectorPairShuffleSiteFinder(new IntrinsicCallReader(calledMethods, intrinsics)),
                    new VectorPairShuffleReplacer()),
                new LiteralStringLengthRewriter(graphBuilder, new StringLengthCallClassifier(calledMethods),
                    KnownLengthAnalyzerFactory.Create(stackValidator, calledMethods)),
                new KnownLengthMemmoveRewriter(knownLengthCalls, settings.SmallBlockOperations == SmallBlockOperationPolicy.Inline),
                new KnownLengthSequenceEqualRewriter(knownLengthCalls, new ReplacedInstructionSplicer(),
                    settings.SmallBlockOperations == SmallBlockOperationPolicy.Inline),
                new KnownLengthBlockCopyRewriter(graphBuilder, KnownLengthAnalyzerFactory.Create(stackValidator, calledMethods),
                    new ReplacedInstructionSplicer()),
            ]),
            // A foreach over an enumerator whose fields the struct replacer left in locals counts as a counted loop, which
            // the same loop rules read.
            // The checks of a loop that counts an index down go before those rules read it too.
            new MethodRewriteSequence([enumeratorLoops, Loops.FallingIndexes.FallingIndexRulesFactory.Create(graphBuilder,
                settings.ArrayBoundsCheckElimination == ArrayBoundsCheckEliminationPolicy.Conservative)]),
            InitializedStaticAccessProver.Create(graphBuilder, dominance, staticAccesses, staticOwners, settings),
            CreateLoopInvariantSlotVersioner(graphBuilder, stackValidator, dominance, calledMethods, intrinsics, vectorLoopMethods,
                settings, nativeIntegerSize, slotTypes),
            deadLoops,
            new SelfTailCallLooper(graphBuilder, stackValidator, selfTailCalls,
                new FrameAddressEscapeDetector(new StackValueOriginAnalysis(), new FrameAddressUseClassifier()), new UnwrittenLocalReadDetector(new CilSlotLivenessAnalyzer(new SlotAccessReader())),
                new UnchangedTailArgumentFinder(new StackEffectResolver(calledMethods)), intrinsics,
                settings.TailRecursionElimination == TailRecursionEliminationPolicy.SelfTailCalls),
            deadValues);
    }

    private static ConstantShuffleRewriter CreateConstantShuffleRewriter(
        IControlFlowGraphBuilder graphBuilder,
        ITypedStackValidator stackValidator,
        IShuffleSiteFinder sites,
        IConstantShuffleReplacer replacer) =>
        new(sites,
            new ConstantShuffleIndexFinder(
                new AddressTakenLocalFinder(), new NonFallthroughEntryFinder(), new StoredVectorProducerFinder(graphBuilder, stackValidator)),
            replacer);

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
                ? new LoopTwinVersionFallback(new EffectFreeEntryPaths(graphBuilder, intrinsics), new HeldValueCounter(graphBuilder, stackValidator))
                : InFunctionLoopVersionFallback.Instance,
            vectorLoopMethods,
            new MovedProofCarrier(),
            objects || addresses || ranges is not null);
    }

    private static ElementwiseLoopVectorizer CreateElementwiseLoopVectorizer(
        IVectorLoopMethodResolver vectorLoopMethods,
        ICalledMethodResolver calledMethods,
        IPureMathCallClassifier pureCalls,
        IIterationLimitReaderFactory iterationLimits,
        bool enabled)
    {
        var parser = new ElementwiseBodyParser(calledMethods, pureCalls);
        return new ElementwiseLoopVectorizer(
            new ElementwiseLoopMatcher(new ElementwiseLoopHeaderReader(new IntCounterStepReader()), parser, new ElementwiseLaneSelector(new ElementwiseLaneSupportDecider(), new ElementwiseHazardFinder())),
            new ElementwiseWalkMatcher(parser, new ElementwiseLaneSupportDecider()),
            new ElementwiseLoopPrefixEmitter(vectorLoopMethods, new ElementwiseHazardFinder(),
                new ElementwiseHazardTestEmitter(vectorLoopMethods)),
            new ElementwiseWalkPrefixEmitter(vectorLoopMethods),
            new CountedWalkFinder(calledMethods),
            new IterationValuesFactory(new CilSlotLivenessAnalyzer(new SlotAccessReader())),
            iterationLimits,
            enabled);
    }
}
