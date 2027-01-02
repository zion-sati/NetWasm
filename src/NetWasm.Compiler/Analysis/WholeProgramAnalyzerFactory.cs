// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.Analysis.Constants.SpanLengths;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Analysis.Constants.StructParameters;
using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Analysis.DynamicCasts;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Analysis.StaticArrays;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Analysis;

internal sealed class WholeProgramAnalyzerFactory(
    ICalledMethodResolverFactory calledMethods,
    ITypeOperandResolverFactory typeOperands,
    IMethodSpecializerFactory specializers,
    IManagedMethodOptimizerFactory optimizers,
    IAttributeQueryMethodSpecializerFactory attributeQueries,
    IDispatchTargetResolverFactory dispatchTargets,
    ITypeRelationshipClassifierFactory typeRelationships,
    ITypeRelationshipKeyResolverFactory typeRelationshipKeys,
    IDelegateTypeRecognizerFactory delegateTypes,
    IReachabilityImportClassifierFactory importClassifiers,
    IReachabilityInstructionAnalyzerFactory instructionAnalyzers,
    IReachableMethodAnalyzerFactory methodAnalyzers,
    ITypeTestPlannerFactory typeTestPlanners,
    IImplicitExceptionDiscoveryFactory exceptionDiscoveries,
    IReachableProgramBuilderFactory programBuilders,
    IReachabilityLedgerFactory ledgers,
    IAllocationCapabilityAnalyzerFactory allocationCapabilities,
    IManagedByRefEffectAnalyzerFactory byRefEffects,
    IBaseTypeResolverFactory baseTypeResolvers,
    IDelegateMethodClassifierFactory delegateMethodClassifiers,
    IDispatchSiteKeyBuilder dispatchSiteKeys,
    IDelegateBindingPlannerFactory delegateBindingPlanners,
    IManagedCallSiteLedgerWriter managedCallSites,
    INullableTypeResolver nullableTypes,
    IReachableMethodBatchObserver reachableMethodBatchObserver,
    IReachabilityClosureObserver reachabilityClosureObserver,
    IReachabilityProgressObserver reachabilityProgressObserver,
    Constants.IReachabilityRoundObserver reachabilityRoundObserver,
    TypeSwitches.ITypeSwitchFoldObserver typeSwitchFolds,
    ITypeClassifierFactory typeClassifiers,
    IControlFlowGraphBuilderFactory graphBuilders,
    ITypedStackValidatorFactory stackValidators,
    IAnalysisStepRecorder steps,
    ICompilerMemoryReleaser memory,
    Reductions.IProgramReductionSelector reductions) : IWholeProgramAnalyzerFactory
{
    private readonly Reductions.IProgramReductionSelector _reductions =
        reductions ?? throw new ArgumentNullException(nameof(reductions));

    public IWholeProgramAnalyzer Create(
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
        Func<MethodDefinitionModel, JavaScriptAsyncMethodBinding?> javaScriptAsyncBindings,
        IRuntimeIntrinsicRegistry intrinsics,
        WasmOptimizationSettings optimizationSettings,
        PlatformWorldCapabilities world,
        ImmutableHashSet<EntityKey>? inliningExcludedCallers = null,
        bool reportsReceiverFlow = false,
        EntityKey? receiverFlowAuditFailure = null,
        bool verifiesRoundReuse = false,
        int? closureOrderSeed = null,
        bool auditsValueSets = false)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(typeRepository);
        ArgumentNullException.ThrowIfNull(fieldRepository);
        ArgumentNullException.ThrowIfNull(methodRepository);
        ArgumentNullException.ThrowIfNull(typeFinder);
        ArgumentNullException.ThrowIfNull(typeDefinitions);
        ArgumentNullException.ThrowIfNull(typeIdentities);
        ArgumentNullException.ThrowIfNull(baseTypeIdentities);
        ArgumentNullException.ThrowIfNull(implementedInterfaces);
        ArgumentNullException.ThrowIfNull(methodBodies);
        ArgumentNullException.ThrowIfNull(methodInstances);
        ArgumentNullException.ThrowIfNull(methodImplementations);
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(javaScriptAsyncBindings);
        ArgumentNullException.ThrowIfNull(intrinsics);
        ArgumentNullException.ThrowIfNull(optimizationSettings);
        ArgumentNullException.ThrowIfNull(world);
        if (optimizationSettings.ConstantArgumentPropagation is not (ConstantArgumentPropagationPolicy.Disabled or
            ConstantArgumentPropagationPolicy.Conservative) ||
            optimizationSettings.StaticArrayPopulationElimination is not (StaticArrayPopulationEliminationPolicy.Disabled or
            StaticArrayPopulationEliminationPolicy.Conservative) ||
            optimizationSettings.ConstantCallFolding is not (ConstantCallFoldingPolicy.Disabled or
            ConstantCallFoldingPolicy.Conservative) ||
            optimizationSettings.SwitchBitTests is not (SwitchBitTestPolicy.Disabled or
            SwitchBitTestPolicy.Conservative) ||
            optimizationSettings.ConditionalSelects is not (ConditionalSelectPolicy.Disabled or
            ConditionalSelectPolicy.Enabled) ||
            optimizationSettings.Devirtualization is not (DevirtualizationPolicy.Disabled or
            DevirtualizationPolicy.ExactType) ||
            optimizationSettings.AllocationElimination is not (AllocationEliminationPolicy.Disabled or
            AllocationEliminationPolicy.Unused) ||
            optimizationSettings.UnwrittenStaticFieldFolding is not (UnwrittenStaticFieldFoldingPolicy.Disabled or
            UnwrittenStaticFieldFoldingPolicy.WholeProgram) ||
            optimizationSettings.KnownArgumentSpecialization is not (KnownArgumentSpecializationPolicy.Disabled or
            KnownArgumentSpecializationPolicy.Copies))
            throw new ArgumentOutOfRangeException(nameof(optimizationSettings));
        var parts = MethodAnalysisParts.Build(
            new(calledMethods, typeOperands, specializers, optimizers, attributeQueries, dispatchTargets,
                typeRelationships, typeRelationshipKeys, delegateTypes, instructionAnalyzers, methodAnalyzers,
                exceptionDiscoveries, baseTypeResolvers, delegateMethodClassifiers, dispatchSiteKeys, graphBuilders, stackValidators),
            metadata, typeRepository, fieldRepository, methodRepository, typeFinder, typeDefinitions, typeIdentities,
            baseTypeIdentities, implementedInterfaces, methodBodies, methodInstances, methodImplementations, symbols,
            intrinsics, optimizationSettings, world, inliningExcludedCallers);
        var baseTypes = parts.BaseTypes;
        var typeFactsClosure = new RuntimeTypeFactsClosurePlanner(
            baseTypes, typeDefinitions, typeIdentities, implementedInterfaces, nullableTypes);
        var comparedCode = new TypeSwitches.ComparedCodeLedger(typeSwitchFolds);
        var foldedTypes = new TypeSwitches.FoldedTypeLedger(comparedCode);
        var constructionFacts = new TypeSwitches.ConstructionFactsReader(baseTypes, implementedInterfaces, typeDefinitions, typeIdentities);
        var relationships = parts.Relationships;
        var relationshipKeys = parts.RelationshipKeys;
        var delegateTypeRecognizer = parts.DelegateTypeRecognizer;
        var calls = parts.Calls;
        var types = parts.Types;
        IMethodRewriteRule ConstantCalls() => parts.ConstantCalls();
        // Folds what a query of the program (IProgramFactQueries) decides, once its calls load the answer.
        MethodSpecializer FoldedAnswers() =>
            new([ConstantCalls(), ConstantBranchFoldingFactory.Create(graphBuilders.Create())]);
        var constantCallFolding = parts.ConstantCallFolding;
        var bodyReductions = EditedMethods.BodyReductionsFactory.Create(parts, metadata, typeRepository, fieldRepository, methodRepository,
            typeFinder, typeDefinitions, typeIdentities, implementedInterfaces, methodInstances, symbols, graphBuilders,
            optimizationSettings, intrinsics);
        IFailedCheckClassifier failedChecks = world.Barebones ? new TrappingFailedChecks() : new ThrowingFailedChecks();
        var reducers = ImmutableArray.CreateBuilder<IReachableProgramReducer>();
        // The calls the one-method rewrite renames, which the receiver flow's replays match to the first build's.
        var renamedCalls = new ReceiverFlow.RenamedCalls();
        // The queries a fact reducer answers, whose as-written returns no return analysis reads.
        var factQueries = new ProgramFactQueries(typeFinder, methodRepository);
        var builtWithoutIL = new BuiltWithoutILBaseTypes(
            world.Barebones ? BuiltWithoutILBaseTypes.BarebonesNames : BuiltWithoutILBaseTypes.EveryName,
            typeFinder, typeIdentities, new BaseTypeChainReader(baseTypes, typeDefinitions));
        var suspendPaths = new SuspendPathMarkerClassifier(typeRepository);
        var nativeDelegates = new NativeDelegateTypeFinder(typeDefinitions, methodRepository);
        // A reducing closure builds the program again after each reduction, so the analyzers
        // share a memo and analyze again only the bodies a reduction rewrote.
        var reducerMemo = new ReachableMethodAnalysisMemo();
        var receiverDependentCalls = new ReceiverFlow.ReceiverDependentCallClassifier();
        var dispatching = new ReceiverFlow.DispatchingMethodCollector(receiverDependentCalls);
        // The reductions that reach new code run first in every round, so the program has stopped growing before an
        // optimization rewrites it on a fact that holds only for the whole program: a constant every call site passes
        // (ConstantArgumentProgramReducer), a field nothing writes or an array nothing reads. A call site, write or read
        // that a later round reached would find a body specialized without it; Type.HasFlag specialized to the one
        // flag its callers had passed answered IsArray with another flag once IDynamicInterfaceCastable's helpers read
        // GetElementType.
        var growing = ImmutableArray.CreateBuilder<IReachableProgramReducer>();
        // The reductions that only take away code nothing can run, by the group each is in. An analysis of a program whose
        // bodies are settled runs no other (IProgramReductionSelector).
        var growingCuts = ImmutableArray.CreateBuilder<IReachableProgramReducer>();
        var cuts = ImmutableArray.CreateBuilder<IReachableProgramReducer>();
        // Correctness, not an optimization: every preset answers a query on a Type known only at run time. The answer
        // follows the reductions' rewrites, which can change the program's run-time types: each round lowers the query
        // again.
        // Both attribute lowerings allocate objects the first closure build's receiver flow never saw and pass them into
        // code it had settled, so a change by either runs the flow again (ReceiverFlowRestart).
        var receiverFlowRestart = new ReceiverFlow.ReceiverFlowRestart();
        // The checks of what earlier rounds changed the program by share one recorder, which the rounds' reducer answers.
        var pendingContradiction = new Contradictions.PendingContradiction();
        var contradictions = new Contradictions.ProgramContradictionRecorder(pendingContradiction);
        var contradictedFolds = new Contradictions.ContradictedFolds();
        var reliances = new ConstantReliances();
        IReachableProgramReducer withdrawal = Attributes.EmptyProgramReducer.Instance;
        ReceiverFlow.ReceiverFlowRestartingReducer Restarting(IReachableProgramReducer reducer) =>
            new(Recorded(reducer), receiverFlowRestart);
        // These lowerings share a round: each finds what is left to lower in the program it is given.
        var lowerings = ImmutableArray.CreateBuilder<IReachableProgramReducer>();
        lowerings.Add(Restarting(bodyReductions.AttributeQueries));
        // Correctness too: DataAnnotations' validation table answers from the run-time types, which the same rewrites
        // change.
        lowerings.Add(Restarting(parts.ValidatedPropertyTables));
        // Correctness too: Type.GetMethod, GetProperty and GetField with a constant name (and flags and parameter types)
        // answer on typeof(X), with descriptors that reach X's member. The descriptors are objects the first build's flow
        // never saw, passed into code it had settled, so a change runs the flow again too.
        lowerings.Add(Restarting(bodyReductions.MethodLookups));
        // Correctness too: a lowered method's await of a virtual or interface call asks the override that runs to take
        // the call directly, and every override it reaches that is not lowered declines the request as it starts.
        lowerings.Add(Recorded(bodyReductions.DirectCalls));
        // Correctness too: a program that allocates a class implementing IDynamicInterfaceCastable has its interface
        // casts, array stores and calls ask such an object, as .NET's runtime does.
        if (bodyReductions.DynamicCasts is { } dynamicCasts) lowerings.Add(Recorded(dynamicCasts));
        growing.Add(new Reductions.SharedRoundProgramReducer(lowerings.ToImmutable()));
        if (optimizationSettings.ConstantArgumentPropagation == ConstantArgumentPropagationPolicy.Conservative)
        {
            var effects = new StackEffectResolver(calls);
            var referenceCalls = new ReferenceCallSourceReader(calls);
            var nonNullValues = new RememberingNonNullValueFlow(NonNullValueFlowFactory.Create(calls, effects), referenceCalls,
                verifiesRoundReuse);
            var specializedMethods = new MemoizingReachableMethodAnalyzer(parts.CreateAnalyzer(), reducerMemo);
            withdrawal = Recorded(new WithdrawnSpecializationReducer(reliances, specializedMethods));
            reducers.Add(ConstantArgumentProgramReducerFactory.Create(
                new RememberingCallArgumentConstantCollector(new CallArgumentConstantCollector(calls, nonNullValues, new ConstantValueFlow(effects, UnreadStaticArrayLengths.Instance), effects,
                    new ParameterAddressReadDecider(new SpanPropertyReadReader(calls), new ParameterFieldLoadReader()),
                    new SpanLengthSourceReaders(
                    [
                        new DefaultSpanReader(),
                        new EmptySpanPropertyReader(),
                        new EmptyStringSpanReader(),
                        new AssembledSpanReader(),
                        new ConstantDataSpanReader(),
                    ]),
                    new DefaultStructReader(),
                    new NewObjectTypeReader(new TypeFacts.CreatedTypeReader(calls, new NullableTypeResolver()), new NullableTypeResolver())), referenceCalls, verifiesRoundReuse),
                new NonNullReturnFinder(nonNullValues, new RunningBodyClassifier(intrinsics, factQueries, suspendPaths)),
                new MethodSpecializer(
                [
                    ConstantCalls(),
                    new KnownSizeRewriter(calls, world.NativeIntegerSize),
                    ConstantBranchFoldingFactory.Create(graphBuilders.Create()),
                ]),
                specializedMethods,
                calls,
                new ReachingStores(StoredSlots.Arguments),
                fieldRepository,
                contradictions,
                reliances));
            // The fields every store fills with a reference that is not null, whose loads then need no null check
            // (List<T>._items in a loop over a list), from the same value flow as the calls that return no null.
            var runtimeFields = new ReceiverFlow.RuntimeWrittenFields(typeRepository);
            var chains = new BaseTypeChainReader(baseTypes, typeDefinitions);
            reducers.Add(new NeverNullFieldProgramReducer(new NeverNullFieldFinder(
                new NeverNullFieldCandidateFinder(
                    fieldRepository,
                    new InstanceFieldDefaults(new ConstructorBuiltClassClassifier(typeIdentities, typeDefinitions, baseTypes), runtimeFields,
                        new ConstantFieldStorageReader(typeDefinitions)),
                    runtimeFields,
                    builtWithoutIL,
                    chains),
                InitializedFieldFinderFactory.Create(effects, calls, fieldRepository, chains),
                new NonNullStoredFieldFinder(nonNullValues,
                    new NonNullReturnFinder(nonNullValues, new RunningBodyClassifier(intrinsics, factQueries, suspendPaths))))));
        }
        if (constantCallFolding is not null)
        {
            reducers.Add(new ConstantCallProgramReducer(constantCallFolding, verifiesRoundReuse));
        }
        // The calls of constants that the last inlining round exposed in each body.
        if (parts.ConstantMathFolding is not null)
        {
            reducers.Add(new ConstantCallProgramReducer(parts.ConstantMathFolding, verifiesRoundReuse));
        }
        if (optimizationSettings.StaticArrayPopulationElimination == StaticArrayPopulationEliminationPolicy.Conservative)
        {
            var initialization = new ValueTypeInitializationClassifier(typeDefinitions, methodRepository);
            reducers.Add(new StaticArrayPopulationReducer(
                    new StaticFieldObservationCollector(),
                    new StaticArrayPopulationPlanner(fieldRepository, calls, types,
                        new ValueConstructorPurityClassifier(new CalleeMethodBodyReader(methodBodies), fieldRepository, intrinsics,
                            initialization),
                        new ClosedTypeIdentityComparer(typeDefinitions), typeDefinitions, initialization)));
        }
        if (optimizationSettings.UnwrittenStaticFieldFolding == UnwrittenStaticFieldFoldingPolicy.WholeProgram)
        {
            reducers.Add(new UnwrittenStaticFieldProgramReducer(
                new FieldWriteCollector(fieldRepository, new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder())),
                fieldRepository,
                typeIdentities,
                typeDefinitions,
                methodRepository,
                new MethodSpecializer(
                [
                    ConstantCalls(),
                    new KnownSizeRewriter(calls, world.NativeIntegerSize),
                    ConstantBranchFoldingFactory.Create(graphBuilders.Create()),
                ]),
                new FoldableStaticFieldClassifier(new ConstantFieldStorageReader(typeDefinitions)),
                new ConstantFieldStorageReader(typeDefinitions)));
            // An instance field no reachable code writes, of an object only IL builds, reads as its default through
            // `this`, so the code its value decides folds (UTF8Encoding's exception fallback, where nothing constructs a
            // throwing UTF8Encoding). At every level, for the reason the static fold runs at every level.
            reducers.Add(new UnwrittenInstanceFieldProgramReducer(
                new InstantiationFieldWriteCollector(fieldRepository, new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder())),
                fieldRepository,
                typeIdentities,
                typeDefinitions,
                new InstanceFieldDefaults(new ConstructorBuiltClassClassifier(typeIdentities, typeDefinitions, baseTypes),
                    new ReceiverFlow.RuntimeWrittenFields(typeRepository), new ConstantFieldStorageReader(typeDefinitions)),
                new MethodSpecializer(
                [
                    ConstantCalls(),
                    new KnownSizeRewriter(calls, world.NativeIntegerSize),
                    ConstantBranchFoldingFactory.Create(graphBuilders.Create()),
                ]),
                new ControlTargetFinder()));
            // Whether the program can observe which objects a monitor holds, which decides whether entering and exiting
            // one records them. Before the constant returns, which would read the query's own answer, true.
            reducers.Add(new MonitorOwnershipFactProgramReducer(typeFinder, methodRepository,
                new MethodSpecializer(
                [
                    ConstantCalls(),
                    ConstantBranchFoldingFactory.Create(graphBuilders.Create()),
                ]),
                contradictions));
            // A call to a method every return of which returns the same constant keeps the call and reads the constant,
            // so what the result decides folds in the caller (System.Text.Json's polymorphism options once no type
            // declares any). At every level, as the field folds that leave such methods behind, unless constant call
            // folding is turned off: this folds a call's result too.
            if (constantCallFolding is not null)
            {
                reducers.Add(new ConstantReturnProgramReducer(
                    new ConstantReturnFinder(graphBuilders.Create(),
                        new ConstantValueFlow(new StackEffectResolver(OperandCalledMethodResolver.Instance), UnreadStaticArrayLengths.Instance),
                        new RunningBodyClassifier(intrinsics, factQueries, suspendPaths),
                        new ReachedInstructionFinder()),
                    new MethodSpecializer(
                    [
                        ConstantCalls(),
                        new KnownSizeRewriter(calls, world.NativeIntegerSize),
                        ConstantBranchFoldingFactory.Create(graphBuilders.Create()),
                    ])));
            }
            // A virtual call nothing the program allocates implements throws, unless a patch may bring a receiver. The calls of
            // an edited method pair with those the last compile dispatched (EditedFlowCallPairer), which this one is not.
            if (optimizationSettings.ProgramTypes == ProgramTypesPolicy.Closed)
            {
                var unimplementedCalls = new UnimplementedVirtualCallProgramReducer(delegateTypeRecognizer,
                    new MethodSpecializer([ConstantBranchFoldingFactory.Create(graphBuilders.Create())]),
                    new BranchTargetFinder(),
                    failedChecks,
                    auditsReceivers: receiverFlowAuditFailure is not null);
                reducers.Add(unimplementedCalls);
                cuts.Add(unimplementedCalls);
            }
            // A call whose receivers all run one method that only its type runs names it, for the inliner. Not in an
            // audit build, whose calls keep their declarations to check their receivers, nor where nothing inlines.
            if (receiverFlowAuditFailure is null &&
                optimizationSettings.ManagedMethodInlining != ManagedMethodInliningPolicy.Disabled)
            {
                reducers.Add(new ReceiverFlow.OneMethodCallProgramReducer(delegateTypeRecognizer,
                    new CompilerHandledCallClassifier(intrinsics), typeDefinitions, receiverDependentCalls, dispatching, renamedCalls));
            }
            if (bodyReductions.UnmatchedTypeTests is { } unmatchedTypeTests)
            {
                reducers.Add(unmatchedTypeTests);
                cuts.Add(unmatchedTypeTests);
            }
            if (bodyReductions.SoleAllocatedTypes is { } soleAllocatedTypes) reducers.Add(soleAllocatedTypes);
            // The name of a type the program knows here, one the reductions above just named included, is text. The Type no
            // longer reaches the code that would have printed it, which only a new run of the receiver flow can see.
            if (constantCallFolding is not null)
            {
                reducers.AddRange(TypeNames.KnownTypeNameRuleFactory.Create(calls, symbols, parts.ClosedTypeNames, graphBuilders.Create(),
                    stackValidators.Create(typeRepository, fieldRepository, methodRepository), typeFinder, methodRepository, methodInstances)
                    .Select(rule => Restarting(new ConstantCallProgramReducer(rule, verifiesRoundReuse))));
                // An audit build's calls keep their declarations to check their receivers, and a patch may add a type.
                if (receiverFlowAuditFailure is null && optimizationSettings.ProgramTypes == ProgramTypesPolicy.Closed)
                {
                    reducers.Add(Restarting(new TypeNames.PrintedReceiverProgramReducer(
                        new TypeNames.PrintedReceiverTypeReader(symbols), parts.ClosedTypeNames,
                        new TypeNames.KnownTypeTextResolver(typeFinder, methodRepository, methodInstances, symbols))));
                }
            }
            // The same fact about every write answers whether the program can change an ambient context, which decides
            // whether a direct runtime-async call needs its callee's catch.
            var contextQuery = new ProgramQueryCallClassifier(typeFinder, methodRepository,
                "System.Runtime.CompilerServices.RuntimeAsync", "ContextsMayChange", "a runtime async method");
            reducers.Add(new RuntimeAsync.ContextChangeFactProgramReducer(
                new FieldWriteCollector(fieldRepository, new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder())),
                typeFinder,
                fieldRepository,
                new ProgramQueryCallFinder(contextQuery),
                new ProgramQueryAnswerer(contextQuery, FoldedAnswers())));
            // Whether a member an expression tree names may change the struct it runs on, which decides whether the
            // interpreter stores a changed struct back.
            var structChanges = new MemberExecution.StructChangeClassifier(new NullableTypeResolver());
            var structQuery = new ProgramQueryCallClassifier(typeFinder, methodRepository,
                "System.Runtime.CompilerServices.RuntimeMemberExecution", "MembersMayChangeStructs", "an expression tree's member");
            reducers.Add(new MemberExecution.StructChangeFactProgramReducer(
                new ProgramQueryCallFinder(structQuery),
                new ProgramQueryAnswerer(structQuery, FoldedAnswers()),
                structChanges,
                contradictions));
            // And the struct in a nullable, for the copies and the stores that only a nullable needs.
            var nullableQuery = new ProgramQueryCallClassifier(typeFinder, methodRepository,
                "System.Runtime.CompilerServices.RuntimeMemberExecution", "MembersMayChangeNullables", "an expression tree's member");
            reducers.Add(new MemberExecution.StructChangeFactProgramReducer(
                new ProgramQueryCallFinder(nullableQuery),
                new ProgramQueryAnswerer(nullableQuery, FoldedAnswers()),
                new MemberExecution.NullableStructChangeClassifier(structChanges),
                contradictions));
            // In the speed mode, a callee only a few calls in the whole program make, each outside its caller's loops,
            // inlines at all of them, as Binaryen inlines a function with one caller. It settles before the cut of code no
            // value leads to and before every optimization: a fact one of them derived from the program is checked again on
            // the program they leave, and inlining a callee after that can hide the values the fact was read from. Only the
            // speed policy's resolver takes a chosen call, so no other mode pays for the reduction or its callers' second
            // round.
            if (optimizationSettings.ManagedMethodInlining == ManagedMethodInliningPolicy.Speed)
            {
                growing.Add(new SettlingProgramReducer(new FewCallSiteInliningProgramReducer(parts.ProgramInlining,
                    new CompilerHandledCallClassifier(intrinsics))));
            }
        }
        // The methods whose calls do nothing but return, which the dead value and dead loop passes may then drop where
        // nothing reads the result, with the levels that drop effect-free values.
        if (optimizationSettings.DeadValueElimination == DeadValueEliminationPolicy.EffectFreeValues)
        {
            var directCalls = new DirectCallReader();
            reducers.Add(new DeadValues.EffectFreeCallProgramReducer(new DeadValues.EffectFreeMethodFinder(
                new DeadValues.EffectFreeBodyReader(
                    new InstructionEffectClassifier(intrinsics, new PureMathCallClassifier(), new VersionMarkReader(intrinsics),
                        new IntegerConstantReader()),
                    new RunningBodyClassifier(intrinsics, factQueries, suspendPaths),
                    new MethodInitializationTriggerClassifier(typeRepository, new PreciseStaticConstructorClassifier(methodRepository)),
                    new Loops.FiniteBodyProver(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new Loops.LoopNestForestBuilder(),
                        new Loops.LoopFinishReaderFactory().Create(calls), new Loops.LoopMethodBuilder()),
                    directCalls)), directCalls));
        }
        // Only optimizations analyze bodies again so often that every analysis is worth keeping: a compile without one
        // keeps no memo, as before, and analyzes again only if a run-time Type query needs another round.
        var optimizations = reducers.Count;
        var concurrency = SelectConcurrency(
            OperatingSystem.IsBrowser(), Environment.ProcessorCount);
        var methodAnalyzerWorkers =
            System.Collections.Immutable.ImmutableArray
                .CreateBuilder<IReachableMethodAnalyzer>(concurrency.WorkerCount + 1);
        var memo = optimizations == 0 ? null : reducerMemo;
        for (var workerIndex = 0; workerIndex < concurrency.AnalyzerCount; workerIndex++)
            methodAnalyzerWorkers.Add(memo is null
                ? parts.CreateAnalyzer()
                : new MemoizingReachableMethodAnalyzer(parts.CreateAnalyzer(), memo));
        var methodAnalyzerBatch = methodAnalyzerWorkers.ToImmutable();
        var methodBatchAnalyzer = CreateMethodAnalysisSessions(
            concurrency.Synchronous, methodAnalyzerBatch,
            reachableMethodBatchObserver, memo is null ? null : new ReachableMethodAnalysisLookup(memo));
        var asyncBindingResolver = new DelegateJavaScriptAsyncBindingResolver(
            javaScriptAsyncBindings);
        var genericConstraints = new ClosedGenericConstraintValidator(
            new MetadataGenericParameterConstraintReader(metadata, typeDefinitions),
            new GenericArgumentSpecialConstraintValidator(typeDefinitions, methodRepository, nullableTypes),
            relationships, typeDefinitions);
        var importClassifier = importClassifiers.Create(
            typeFinder,
            typeDefinitions,
            methodRepository,
            delegateTypeRecognizer,
            asyncBindingResolver,
            new JavaScriptConversionResolver(typeFinder, methodRepository, methodInstances, symbols),
            intrinsics,
            symbols,
            genericConstraints,
            world.Barebones);
        var objectDispatchSharing = new ObjectDispatchSharing(optimizationSettings.ObjectDispatch);
        var exportFailureRooter = new JavaScriptExportFailureRooter(
            new JavaScriptConversionResolver(typeFinder, methodRepository, methodInstances, symbols));
        var replaceable = ReplaceableMethodClassifierFactory.Create(optimizationSettings.PatchableAssemblies);
        IReachableProgramBuilder programBuilder = new RequiredTypeDependencyProgramBuilder(new StaticAccessInitializerAgreementProgramBuilder(
            programBuilders.Create(
                delegateBindingPlanners.Create(relationships),
                objectDispatchSharing,
                new DispatchSiteTargetSelector(relationships, relationshipKeys),
                parts.PreinitializedTypes,
                optimizationSettings.ProgramTypes,
                verifiesRoundReuse),
            methodRepository, parts.StaticAccessInitializers),
            new RequiredTypeDependencyValidator(typeDefinitions, baseTypeIdentities, implementedInterfaces, genericConstraints),
            typeIdentities, new CompilerDiagnosticDependencyPathBinder());
        if (world.Barebones)
            programBuilder = new ArrayStores.ArrayStoreTestProgramBuilder(programBuilder, new ArrayStores.ArrayStoreTestPlanner(relationships, relationshipKeys));
        var dispatchTargetBodies = new DispatchTargetBodyClassifier(intrinsics);
        var memberExecutionDemands = new MemberExecutionDemandClassifier(intrinsics);
        var dispatchTargetResolver = dispatchTargets.Create(
            typeFinder,
            typeDefinitions,
            methodRepository,
            methodImplementations,
            implementedInterfaces,
            methodInstances,
            symbols,
            relationships,
            baseTypes);
        var flowBaseTypes = new ReceiverFlow.ReceiverFlowBaseTypes(typeDefinitions, baseTypes);
        var receiverFlowServices = new ReceiverFlow.ReceiverFlowServices(
            new ReceiverFlow.ReceiverFlowBatchSummarizerFactory(new ReceiverFlow.ReceiverFlowSummarizerFactory(calls, types,
                fieldRepository, delegateTypeRecognizer, dispatchSiteKeys,
                new ReceiverFlow.RuntimeWrittenFields(typeRepository),
                new ReceiverFlow.ReflectionObjectBounds(typeFinder, typeIdentities), typeIdentities,
                new ReceiverFlow.ReceiverFlowInlineArrays(typeDefinitions, fieldRepository), parts.PlacedReferences)),
            new ReceiverFlow.AddressCallClassifier(), delegateTypeRecognizer, relationships, relationshipKeys, intrinsics,
            parts.TypeNumbering, parts.RetypedReferences, new ReceiverFlow.ReceiverFlowFieldLayouts(typeDefinitions, fieldRepository, flowBaseTypes), flowBaseTypes,
            new ReceiverFlow.ReceiverFlowArgumentTypeReader(new ArgumentTypeReader()));
        // The mode the early cutoff serves, with every virtual call dispatched by flow, record what each method gives
        // the flow in its contribution, fingerprinted from the summaries the first closure build's engine applies.
        var flowSummaries = optimizationSettings.Mode == ManagedOptimizationMode.Development &&
            optimizationSettings.ReceiverFlowDispatch == ReceiverFlowDispatchPolicy.EveryVirtualCall
                ? new ReceiverFlow.ReceiverFlowSummaryFingerprints()
                : null;
        // What a body's instructions reach, applied for the body and for each comparison's group as it opens.
        var structComparisons = new StructComparisonReacher(new StructComparisonResolver(intrinsics), new ComparedFieldMethodReader(
            new StructComparisonPlanner(typeDefinitions, fieldRepository, methodRepository, nullableTypes),
            new StructFieldMethodResolver(typeDefinitions, methodRepository, nullableTypes)));
        var instructionApplier = new ReachabilityInstructionApplier(typeIdentities, structComparisons);
        IReachabilityClosureBuilder closure = new ReachabilityClosureBuilder(
            new ReachabilitySessionFactory(
                ledgers,
                new GenericCycleSessionFactory(typeFinder, methodRepository, methodInstances, symbols,
                    parts.CalleeReaders.NamedParameters),
                methodBatchAnalyzer,
                new DispatchCandidateIndexFactory(relationships, relationshipKeys, parts.RememberedRelationships),
                delegateTypeRecognizer,
                fieldRepository,
                world.Barebones
                    ? new NoFinalizers()
                    : new CachingFinalizerResolver(new FinalizerResolver(typeDefinitions, methodRepository, baseTypes)),
                importClassifier,
                new MethodInitializationTriggerClassifier(
                    typeRepository,
                    new PreciseStaticConstructorClassifier(methodRepository)),
                new IntrinsicAddressBodyPlanner(intrinsics),
                methodInstances,
                methodRepository,
                parts.ModuleInitializers,
                nullableTypes,
                symbols,
                typeDefinitions,
                typeFinder,
                typeIdentities,
                typeRepository,
                parts.TypeInitializers,
                failedChecks,
                world.Barebones ? new LibraryAllocationMethodFinder(typeFinder, methodRepository) : new RuntimeAllocationMethodFinder()),
            optimizationSettings.PatchAppends == PatchAppendPolicy.Missing
                ? new RuntimeExceptionRootSeeder(new RunningDelegateRootSeeder(
                    new ReachabilityRootSeeder(methodRepository, typeDefinitions, typeIdentities, typeFinder), new DelegateMethodClassifier(delegateTypeRecognizer)))
                : new ReachabilityRootSeeder(methodRepository, typeDefinitions, typeIdentities, typeFinder),
            ReachabilityQueueDrainerFactory.Create(
                new ReachableMethodApplier(instructionApplier,
                    new JavaScriptErrorConstructorRecorder(typeFinder, methodRepository, exportFailureRooter),
                    new LazyPieceStopRecorder(typeRepository, methodRepository, methodInstances, symbols),
                    new ReachableCatchTypeApplier(),
                    world.Barebones ? new LibraryReplacedExceptions(typeFinder, methodRepository) : new CollectedReplacedExceptions()),
                new ReachabilityImportApplier(typeIdentities, new JavaScriptExportBoundaryRecorder(exportFailureRooter)),
                dispatchTargetResolver,
                structComparisons,
                managedCallSites,
                new CompilerDiagnosticProvenanceBinder(),
                reachabilityClosureObserver,
                reachabilityProgressObserver,
                closureOrderSeed is { } seed ? new SeededClosureWorkOrder(seed) : QueuedClosureWorkOrder.Instance,
                new TypeSwitches.TypeSwitchOpenings(typeFactsClosure, constructionFacts),
                new TypeSwitches.TypeSwitchGroupApplier(instructionApplier, new ReachableCatchTypeApplier())),
            new ReachabilityDerivedRootExpander(
                RuntimeReachabilityExpanderFactory.Create(
                    SharedObjectDispatchResolverFactory.Create(typeFinder, methodRepository, methodInstances, symbols, optimizationSettings.ProgramTypes),
                    objectDispatchSharing,
                    delegateTypeRecognizer,
                    RuntimeIntrinsicTypeRootPlannerFactory.Create(intrinsics, nullableTypes, typeDefinitions,
                        new ArrayCreationRootPlanner(typeDefinitions),
                        new StructureMarshallingClosure(typeDefinitions, fieldRepository, baseTypes),
                        new MarshallableDelegateResolver(
                            new NativeDelegateMarshallerResolver(typeFinder, typeDefinitions, methodRepository),
                            nativeDelegates, new NativeCallbackFinder(nativeDelegates, methodRepository), methodRepository,
                            new CalleeFacts.RecordingCalleeMethodBodyReader(new CalleeMethodBodyReader(methodBodies), parts.EvaluatedMethods)),
                        new SharedArrayShapeResolver(typeFinder)),
                    new SharedArrayTypeOfResolver(typeFinder, methodRepository, methodInstances, symbols),
                    typeDefinitions,
                    typeIdentities,
                    new ObjectArrayDelegateAdapterPlanner(
                        intrinsics,
                        delegateTypeRecognizer,
                        typeFinder,
                        typeDefinitions,
                        methodRepository,
                        methodInstances,
                        symbols),
                    steps,
                    verifiesRoundReuse),
                new MemberReachabilityExpander(
                    new MemberDescriptorPlanner(new MetadataPropertyAccessorResolver(
                        [.. metadata.Assemblies.SelectMany(assembly =>
                            assembly.Properties.Values)],
                        methodInstances)),
                    memberExecutionDemands,
                    MemberExecutionPlannerFactory.Create(
                        memberExecutionDemands,
                        delegateTypeRecognizer,
                        typeFinder,
                        methodRepository,
                        methodInstances,
                        symbols,
                        nullableTypes,
                        typeDefinitions),
                    new Reachability.Expansion.MemberDispatchTargetExpander(
                        dispatchTargetResolver,
                        dispatchTargetBodies,
                        SharedObjectDispatchResolverFactory.Create(typeFinder, methodRepository, methodInstances, symbols, optimizationSettings.ProgramTypes)),
                    dispatchTargetBodies),
                new TypeFactsReachabilityExpander(typeFactsClosure, typeIdentities, verifiesRoundReuse),
                steps),
            programBuilder,
            delegateTypeRecognizer,
            typeTestPlanners.Create(types, relationships, relationshipKeys, optimizationSettings.ProgramTypes),
            new ModuleInitializerOrderer(BuildModuleDependencies(metadata)),
            steps,
            memory,
            optimizationSettings.ReceiverFlowDispatch == ReceiverFlowDispatchPolicy.NoCall
                ? new ReceiverFlow.NoReceiverFlowFactory()
                : new ReceiverFlow.ClosureReceiverFlowFactory(receiverFlowServices,
                optimizationSettings.ReceiverFlowDispatch, failOnUnreachedBodies: receiverFlowAuditFailure is not null,
                flowSummaries is null ? ReceiverFlow.IgnoredReceiverFlowSummaries.Instance : flowSummaries,
                // A check's graph has a memo of its own, or a check would read the pairs it checks.
                new ReceiverFlow.ReplayedExpansions(verifiesRoundReuse, new ReceiverFlow.EqualReceiverSetSharingFactory(),
                    () => new ReceiverFlow.ReceiverFlowGraph(relationships, relationshipKeys,
                        new TypePairMemo(parts.TypeNumbering), parts.RetypedReferences).Within),
                renamedCalls,
                receiverFlowRestart,
                verifiesRoundReuse),
            // A comparison with typeof(X) answers false where nothing the program reaches can make X's Type object, so a
            // type switch loses its arms for such types at every level, in each closure build.
            new TypeSwitches.TypeSwitchFolder(
                new TypeSwitches.KeptFoldVerifier(contradictions, contradictedFolds),
                new TypeSwitches.TypeSwitchClosedGroupFinder(),
                TypeSwitches.TypeSwitchBodyFolderComposition.Create(graphBuilders.Create(), stackValidators.Create(typeRepository, fieldRepository, methodRepository)),
                foldedTypes),
            new TypeSwitches.TypeObjectProducibilityAnalyzer(typeFactsClosure,
                new TypeSwitches.TypeTableScanReader(calls, new TypeSwitches.ConstructedTypeLookupReader(new NonFallthroughEntryFinder())),
                constructionFacts));
        ValueSets.IValueFlowRunner ValueFlows(int variableAllowance, bool followsObjects) =>
            ValueSets.ValueFlowRunnerFactory.Create(receiverFlowServices, calls, types, typeDefinitions, typeIdentities, typeRepository,
                fieldRepository, baseTypes, dispatchSiteKeys, delegateTypeRecognizer, intrinsics, factQueries,
                new RunningBodyClassifier(intrinsics, factQueries, suspendPaths), builtWithoutIL, variableAllowance, followsObjects);
        ValueSets.Cuts.WithheldCodeCutter Cutter() => new(new UnreachableInstructionRewriter(graphBuilders.Create(), new UnreachableInstructionEraser()));
        ValueSets.IValueFlowRunner? valueFlows = null;
        ValueSets.IValueFlowRunner? closerValueFlows = null;
        // Where nothing is cut, no cut code can be back: what contradicts a fact fails the compile.
        IReachableProgramReducer repeatedCut = Attributes.EmptyProgramReducer.Instance;
        var leavesOutUntakenBranches = optimizationSettings.UntakenBranchElimination == UntakenBranchEliminationPolicy.WholeProgram;
        // Value sets follow the whole program, so not where each method is analyzed alone. A compile that writes a trace reports
        // them. The code no value runs is cut, or audited, once the program has stopped growing: what is found is what the
        // program's values are, which no later reduction changes.
        if (optimizationSettings.Mode != ManagedOptimizationMode.Development)
        {
            valueFlows = ValueFlows(ValueSets.BodyWalks.TrackedVariables.Allowance, followsObjects: false);
            if (reportsReceiverFlow && receiverFlowAuditFailure is null)
            {
                closure = new ValueSets.ValueSetReportingClosureBuilder(closure,
                    new ValueSets.ValueSetAnalyzer(valueFlows, new ValueSets.ValueSetRunReporter(new ValueSets.WithheldArmFinder())),
                    steps);
            }
            IReachableProgramReducer? withheld = auditsValueSets
                ? new ValueSets.Audit.ValueSetAuditReducer(valueFlows,
                    new ValueSets.Audit.AuditStopFinder(new ValueSets.WithheldArmFinder(), new ValueSets.WithheldRestFinder()),
                    new ValueSets.Audit.AuditStopInserter(new ValueSets.Audit.AuditMethodFinder(typeFinder, methodRepository, "Fail")),
                    new ValueSets.Audit.AuditReturnChecker(new ValueSets.Audit.AuditMethodFinder(typeFinder, methodRepository, "Check")))
                : leavesOutUntakenBranches ? new ValueSets.Cuts.WithheldCodeReducer(valueFlows,
                    new ValueSets.WithheldArmFinder(), new ValueSets.WithheldRestFinder(), Cutter())
                : null;
            if (leavesOutUntakenBranches && !auditsValueSets)
            {
                var boxQuery = new ProgramQueryCallClassifier(typeFinder, methodRepository,
                    "System.Runtime.CompilerServices.RuntimeMemberExecution", "IsChangeableStruct", "an expression tree's constant");
                growing.Add(Restarting(
                    new ValueSets.Cuts.StructBoxQueryReducer(valueFlows, new ProgramQueryCallFinder(boxQuery), boxQuery,
                        new ProgramQueryAnswerer(boxQuery, FoldedAnswers()))));
                closerValueFlows = ValueFlows(ValueSets.BodyWalks.TrackedVariables.CloserAllowance, followsObjects: true);
                repeatedCut = new ReceiverFlow.ReceiverFlowRestartingReducer(new RecordedProgramReducer("repeated cut",
                    new ValueSets.Cuts.WithheldCodeReducer(closerValueFlows,
                        new ValueSets.Cuts.UncutArmFinder(new ValueSets.WithheldArmFinder()), new ValueSets.WithheldRestFinder(), Cutter()), steps), receiverFlowRestart);
            }
            if (withheld is not null)
            {
                var once = Restarting(new OnceProgramReducer(withheld));
                growing.Add(once);
                // An audit writes checks into the bodies and cuts nothing.
                if (!auditsValueSets) growingCuts.Add(once);
            }
        }
        var newReferences = new Reductions.NewReferenceDetector();
        var every = new ReachableProgramReductionChain(newReferences, Recorded(growing), Recorded(reducers));
        var classTests = optimizationSettings.MadeObjectClassTests == MadeObjectClassTestPolicy.Disabled
            ? null
            : new Fusion.Guards.ClassTestProgramReducer(receiverDependentCalls, dispatching, parts.ClassTests);
        IReachabilityClosureBuilder reduced = new ReducingReachabilityClosureBuilder(closure,
            new Contradictions.ContradictionResolvingReducer(
                _reductions.Select(
                    classTests is null ? every : new Reductions.FollowingProgramReducer(every, Recorded(classTests)),
                    new ReachableProgramReductionChain(newReferences, Recorded(growingCuts), Recorded(cuts))),
                pendingContradiction, new BrokenRelianceReducer(reliances, repeatedCut, withdrawal)),
            steps,
            memory,
            reachabilityRoundObserver,
            new Contradictions.SettledContradictionChecker(pendingContradiction, receiverFlowRestart, contradictedFolds,
                valueFlows is not null && closerValueFlows is not null
                    ? new ValueSets.Cuts.WithheldCodeChecker(
                        new ValueSets.Cuts.ReachedStopFinder(valueFlows, closerValueFlows), receiverFlowRestart, steps)
                    : UncheckedSettledProgram.Instance));
        reduced = new CollectionFactsClosureBuilder(reduced,
            allocationCapabilities.Create(
                typeRepository,
                fieldRepository,
                methodRepository,
                intrinsics,
                typeClassifiers.Create(metadata),
                replaceable),
            byRefEffects.Create(methodRepository, intrinsics, replaceable),
            steps);
        // Each analyzed method's contribution covers what it gives the flow on the program the rounds settle on.
        reduced = new ReceiverFlow.FlowContributionRecordingClosureBuilder(reduced,
            flowSummaries is null
                ? new ReceiverFlow.NoMethodFlowContributions()
                : new ReceiverFlow.MethodFlowContributionRecorder(flowSummaries, parts.FlowFingerprints),
            steps);
        if (optimizationSettings.UnwrittenStaticFieldFolding == UnwrittenStaticFieldFoldingPolicy.WholeProgram)
            reduced = new WrittenFieldRecordingClosureBuilder(reduced, new FieldWriteCollector(fieldRepository, new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder())),
                new InstantiationFieldWriteCollector(fieldRepository, new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder())));
        reduced = new CalleeFacts.EvaluatedMethodRecordingClosureBuilder(reduced, parts.EvaluatedMethods);
        // Only a compile that may append keeps the program's items as a set (MethodContributionComposition).
        if (optimizationSettings.PatchAppends == PatchAppendPolicy.Missing)
        {
            reduced = new TypeSwitches.FoldedTypeRecordingClosureBuilder(reduced, foldedTypes, new ProgramItemHasher());
            reduced = new TypeSwitches.ComparedCodeRecordingClosureBuilder(reduced, comparedCode, new EditedMethods.DecidedCodeAnalyzer(parts.CreateAnalyzer()));
        }

        // The queries the reductions leave to their run-time paths are known once the program settles.
        reduced = new Attributes.UnplannedAttributeQueryClosureBuilder(reduced, parts.UnplannedAttributeQueries);
        if (reportsReceiverFlow || receiverFlowAuditFailure is not null)
        {
            reduced = new ReceiverFlow.ReceiverFlowReportingClosureBuilder(reduced,
                new ReceiverFlow.ReceiverFlowAnalyzer(receiverFlowServices),
                steps,
                receiverFlowAuditFailure);
        }
        return new WholeProgramAnalyzer(reduced);
    }

    // Each reduction as an analysis step of its own (RecordedProgramReducer), named for its type.
    private ImmutableArray<IReachableProgramReducer> Recorded(ImmutableArray<IReachableProgramReducer>.Builder reducers) =>
        [.. reducers.Select(Recorded)];

    private IReachableProgramReducer Recorded(IReachableProgramReducer reducer) =>
        new RecordedProgramReducer($"reduction {reducer.GetType().Name}", reducer, steps);

    internal static AnalysisConcurrency SelectConcurrency(
        bool browserHost, int processorCount) => browserHost
        ? new(1, true)
        : new(processorCount, false);

    // The last analyzer is the closure's own; the rest are the pool's workers.
    internal static IReachableMethodAnalysisSessionFactory CreateMethodAnalysisSessions(
        bool synchronous,
        ImmutableArray<IReachableMethodAnalyzer> analyzers,
        IReachableMethodBatchObserver observer,
        IReachableMethodAnalysisLookup? known = null) => synchronous || analyzers.Length == 1
        ? new SynchronousReachableMethodAnalysisSessionFactory(analyzers[0], observer)
        : new PooledReachableMethodAnalysisSessionFactory(analyzers[..^1], analyzers[^1], observer, known);

    private static Dictionary<AssemblyIdentity, IReadOnlyList<AssemblyIdentity>>
        BuildModuleDependencies(MetadataCompilationSnapshot metadata)
    {
        var aliases = metadata.ReferenceAssemblyAliases ??
            ImmutableDictionary<string, string>.Empty;
        return metadata.Assemblies.ToDictionary(
            assembly => assembly.Identity,
            assembly => (IReadOnlyList<AssemblyIdentity>)[
                .. assembly.References.Select(reference => new AssemblyIdentity(
                    aliases.TryGetValue(reference, out var alias) ? alias : reference))
            ]);
    }
}

internal readonly record struct AnalysisConcurrency(
    int WorkerCount,
    bool Synchronous)
{
    // One analyzer per worker and one for the closure's own thread; a synchronous closure
    // analyzes on its own thread alone.
    public int AnalyzerCount => Synchronous ? 1 : WorkerCount + 1;
}

internal sealed class DelegateJavaScriptAsyncBindingResolver(
    Func<MethodDefinitionModel, JavaScriptAsyncMethodBinding?> resolve) :
    IJavaScriptAsyncBindingResolver
{
    private readonly Func<MethodDefinitionModel, JavaScriptAsyncMethodBinding?> _resolve =
        resolve ?? throw new ArgumentNullException(nameof(resolve));

    public JavaScriptAsyncMethodBinding? Resolve(MethodDefinitionModel method) =>
        _resolve(method);
}
