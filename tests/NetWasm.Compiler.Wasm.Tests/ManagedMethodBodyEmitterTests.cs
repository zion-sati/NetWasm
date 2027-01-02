// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Core.IntermediateRepresentation.Members;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;
using NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.Logging.Abstractions;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

public sealed class ManagedMethodBodyEmitterTests
{
    [Fact]
    public void HeapSamplerReportsTheCurrentManagedHeap()
    {
        Assert.True(new ManagedHeapSampler().Sample() > 0);
    }

    [Fact]
    public void BodyEmitterDelegatesToBodyAndSequenceCapabilities()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(ConstructorKey);
        var structured = Structure(program, method, I(0, CilOperation.Return));
        var roots = new MethodRootMap(ConstructorKey, [], []);
        var byRefEffects = new ManagedByRefMethodEffects([0], [], []);
        var target = CreateInstructionModuleTarget(program).With(new()
        {
            MemberExecution = MemberExecutionPlan.Empty with { MethodInvokers = [EntryKey] },
        }) with
        {
            EnableAddressTakenAggregatePromotion = true,
            HoistArrayNullChecks = true,
            CreatesBoundedArrays = false,
            LoopRotation = LoopRotationPolicy.Guarded,
            EliminateArrayStoreChecks = true,
            ManagedByRefEffects = Lookups.Of(
                ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty.Add(
                    "Tests.Caller",
                    byRefEffects)),
        };
        var functionIndices = CreateFunctionIndexResolver(program);
        var expectedEnvironment = new FilterEnvironmentLayout(
            8,
            1,
            4,
            ImmutableDictionary<CapturedSlot, FilterCapture>.Empty);
        var expectedCounts = ImmutableDictionary<int, int>.Empty.Add(4, 2);
        var expected = new ManagedMethodEmission(
            [1, 2, 3],
            expectedEnvironment,
            17);
        var methods = new RecordingMethodEmitter(expected);
        var sequences = new RecordingSequenceEmitter(expectedCounts);
        var heap = new RecordingHeapSampler(100, 200);
        var promotionPlan = new AddressTakenScalarPromotionPlan(
            ImmutableDictionary<int, CliTypeIdentity>.Empty.Add(
                0,
                CliTypeIdentity.FromStackKind(CliValueKind.I4)),
            []);
        var promotions = new RecordingPromotionPlanner(promotionPlan);
        var aggregateType = CliTypeIdentity.Named(new("body-tests"), "Tests", "Aggregate", true);
        var aggregatePromotionPlan = AddressTakenAggregatePromotionPlan.Empty with
        {
            PromotedLocals = ImmutableDictionary<int, AddressTakenAggregateLocalPlan>.Empty.Add(2,
                AddressTakenAggregateLocalPlan.CreateI4Storage(aggregateType, 8)),
        };
        var aggregatePromotions = new RecordingAggregatePromotionPlanner(
            aggregatePromotionPlan);
        var managedByRefPromotionPlan = ManagedByRefAggregatePromotionPlan.Empty with
        {
            PromotedParameters = ImmutableDictionary<int, ManagedByRefAggregateParameterPlan>.Empty.Add(1,
                new(aggregateType, 8, AddressTakenAggregateLocalPlan.CreateI4Storage(aggregateType, 8).StorageSlots)),
        };
        var managedByRefPromotions = new RecordingManagedByRefPromotionPlanner(
            managedByRefPromotionPlan);
        var aggregateStorage = new ManagedAggregateStorage(
            new(ManagedAggregateStorageKind.Argument, 0),
            CliTypeIdentity.FromStackKind(CliValueKind.I4),
            sizeof(int),
            true);
        var aggregatePlan = ManagedAggregateSsaPlan.Empty with
        {
            Storages = ImmutableDictionary<
                ManagedAggregateStorageId,
                ManagedAggregateStorage>.Empty.Add(
                    aggregateStorage.Id,
                    aggregateStorage),
        };
        var projectedRoots = new MethodRootMap(ConstructorKey, [], []);
        var managedValues = new RecordingValuePlanBuilder(
            new(projectedRoots, aggregatePlan));
        var emitter = new ManagedMethodBodyEmitter(
            methods,
            sequences,
            new StackTraceMethodIdProvider(),
            heap,
            promotions,
            aggregatePromotions,
            managedByRefPromotions,
            managedValues);

        var result = emitter.Emit(
            method,
            new ManagedMethodIdentity("Tests.Caller"),
            structured,
            roots,
            target,
            functionIndices);

        Assert.Equal(expected.Body, result.Body);
        Assert.Equal(expected.WasmInstructionCount, result.WasmInstructionCount);
        Assert.Equal(expectedEnvironment, result.FilterEnvironment);
        Assert.Equal(expectedCounts, result.OriginalBlockEmissionCounts);
        Assert.Equal(ConstructorKey.ToString(), result.MethodKey);
        Assert.Same(method, methods.Method);
        Assert.Same(structured, methods.Structured);
        Assert.Same(target.MethodPlans.NativeImports, methods.NativeImports);
        Assert.Same(target.MethodPlans.MemberExecution, methods.MemberExecution);
        Assert.Same(byRefEffects, methods.ByRefEffects);
        Assert.True(methods.HoistArrayNullChecks);
        Assert.False(methods.CreatesBoundedArrays);
        Assert.Equal(LoopRotationPolicy.Guarded, methods.LoopRotation);
        Assert.True(methods.EliminateArrayStoreChecks);
        Assert.Same(promotionPlan, methods.AddressTakenScalarPromotions);
        Assert.Same(
            aggregatePromotionPlan,
            methods.AddressTakenAggregatePromotions);
        Assert.Same(
            managedByRefPromotionPlan,
            methods.ManagedByRefAggregatePromotions);
        Assert.Same(structured, promotions.Request!.Method);
        Assert.Equal(new ManagedMethodIdentity("Tests.Caller"), promotions.Request.Caller);
        Assert.Same(target.ManagedCallSites, promotions.Request.CallSites);
        Assert.Same(target.ManagedByRefEffects, promotions.Request.ByRefEffects);
        Assert.False(promotions.Request.Enabled);
        Assert.Same(structured, aggregatePromotions.Request!.Method);
        Assert.Same(target.ManagedCallSites, aggregatePromotions.Request.CallSites);
        Assert.Same(target.ManagedByRefEffects, aggregatePromotions.Request.ByRefEffects);
        Assert.True(aggregatePromotions.Request.Enabled);
        Assert.Same(structured, managedByRefPromotions.Request!.Method);
        Assert.Same(target.ManagedCallSites, managedByRefPromotions.Request.CallSites);
        Assert.True(managedByRefPromotions.Request.Enabled);
        Assert.Same(structured, managedValues.Request!.Method);
        Assert.Same(roots, managedValues.Request.RootMap);
        Assert.Same(target.ManagedByRefEffects, managedValues.Request.ByRefEffects);
        Assert.True(managedValues.Request.Enabled);
        Assert.Equal(2, managedValues.Request.ReservedStorages.Count);
        Assert.Contains(new ManagedAggregateStorageId(ManagedAggregateStorageKind.Local, 2), managedValues.Request.ReservedStorages);
        Assert.Contains(new ManagedAggregateStorageId(ManagedAggregateStorageKind.Argument, 1), managedValues.Request.ReservedStorages);
        Assert.Same(projectedRoots, methods.RootMap);
        Assert.Same(aggregatePlan, methods.ManagedAggregateValues);
        Assert.Same(target, sequences.Target);
        Assert.Same(functionIndices, sequences.FunctionIndices);
        Assert.Equal(structured.Body, sequences.Sequence);
        Assert.Null(result.PeakObservedManagedMemoryBytes);
        Assert.Equal(0, heap.CallCount);
        Assert.Throws<ArgumentNullException>(() => new ManagedMethodBodyEmitter(methods, sequences,
            new StackTraceMethodIdProvider(), heap, null!, aggregatePromotions, managedByRefPromotions, managedValues));
        Assert.Throws<ArgumentNullException>(() => new ManagedMethodBodyEmitter(
            methods,
            sequences,
            new StackTraceMethodIdProvider(),
            null!,
            AddressTakenScalarPromotionPlannerFactory.Create(),
            new RecordingAggregatePromotionPlanner(
                AddressTakenAggregatePromotionPlan.Empty),
            new RecordingManagedByRefPromotionPlanner(
                ManagedByRefAggregatePromotionPlan.Empty),
            new RecordingValuePlanBuilder()));
        Assert.Throws<ArgumentNullException>(() => new ManagedMethodBodyEmitter(
            methods,
            sequences,
            new StackTraceMethodIdProvider(),
            heap,
            AddressTakenScalarPromotionPlannerFactory.Create(),
            null!,
            new RecordingManagedByRefPromotionPlanner(
                ManagedByRefAggregatePromotionPlan.Empty),
            new RecordingValuePlanBuilder()));
        Assert.Throws<ArgumentNullException>(() => new ManagedMethodBodyEmitter(
            methods,
            sequences,
            new StackTraceMethodIdProvider(),
            heap,
            AddressTakenScalarPromotionPlannerFactory.Create(),
            new RecordingAggregatePromotionPlanner(
                AddressTakenAggregatePromotionPlan.Empty),
            null!,
            new RecordingValuePlanBuilder()));
        Assert.Throws<ArgumentNullException>(() => new ManagedMethodBodyEmitter(
            methods,
            sequences,
            new StackTraceMethodIdProvider(),
            heap,
            AddressTakenScalarPromotionPlannerFactory.Create(),
            new RecordingAggregatePromotionPlanner(
                AddressTakenAggregatePromotionPlan.Empty),
            new RecordingManagedByRefPromotionPlanner(
                ManagedByRefAggregatePromotionPlan.Empty),
            null!));
    }

    [Fact]
    public void BodyEmitterAllowsAnActorToOmitSequenceEmission()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(ConstructorKey);
        var structured = Structure(program, method, I(0, CilOperation.Return));
        var methods = new RecordingMethodEmitter(
            new([], FilterEnvironmentLayout.Empty, 0),
            invokeBody: false);
        var emitter = new ManagedMethodBodyEmitter(
            methods,
            new RecordingSequenceEmitter([]),
            new StackTraceMethodIdProvider(),
            new RecordingHeapSampler(),
            AddressTakenScalarPromotionPlannerFactory.Create(),
            new RecordingAggregatePromotionPlanner(
                AddressTakenAggregatePromotionPlan.Empty),
            new RecordingManagedByRefPromotionPlanner(
                ManagedByRefAggregatePromotionPlan.Empty),
            new RecordingValuePlanBuilder());

        var result = emitter.Emit(
            method,
            new ManagedMethodIdentity("Tests.Caller"),
            structured,
            new MethodRootMap(ConstructorKey, [], []),
            CreateInstructionModuleTarget(program),
            CreateFunctionIndexResolver(program));

        Assert.Empty(result.OriginalBlockEmissionCounts);
    }

    [Fact]
    public void FactoryCreatesIndependentBodyActors()
    {
        var factory = new ManagedMethodBodyEmitterFactory(
            new RecordingMethodEmitter(new([], FilterEnvironmentLayout.Empty, 0)),
            new RecordingSequenceEmitter([]),
            new StackTraceMethodIdProvider(),
            new RecordingHeapSampler(),
            AddressTakenScalarPromotionPlannerFactory.Create(),
            new RecordingAggregatePromotionPlanner(
                AddressTakenAggregatePromotionPlan.Empty),
            new RecordingManagedByRefPromotionPlanner(
                ManagedByRefAggregatePromotionPlan.Empty),
            new RecordingValuePlanBuilder(),
            NullLogger<WasmModuleEmitterFactory>.Instance,
            new MethodDefectExceptionFactory());

        var first = factory.Create();
        var second = factory.Create();

        Assert.NotSame(first, second);
        Assert.IsType<MethodAttributingManagedMethodBodyEmitter>(first);
        Assert.IsType<MethodAttributingManagedMethodBodyEmitter>(second);
    }

    [Fact]
    public void DiagnosticDecoratorLogsSuccessAndFailureThroughTheLoggerContract()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(ConstructorKey);
        var structured = Structure(program, method, I(0, CilOperation.Return));
        var roots = new MethodRootMap(ConstructorKey, [], []);
        var target = CreateInstructionModuleTarget(program);
        var functionIndices = CreateFunctionIndexResolver(program);
        var logger = new RecordingLogger<WasmModuleEmitterFactory>();
        var successfulInner = new RecordingBodyEmitter();
        var successful = Assert.IsAssignableFrom<IManagedMethodBodyEmitter>(
            new ManagedMethodBodyDiagnosticDecorator(successfulInner, logger));

        var result = successful.Emit(
            method,
            new ManagedMethodIdentity("Tests.Caller"),
            structured,
            roots,
            target,
            functionIndices);

        Assert.Equal("emitted", result.MethodKey);
        Assert.Equal([4300, 4301], logger.Entries.Select(entry => entry.EventId.Id));
        Assert.All(logger.Entries, entry => Assert.Null(entry.Exception));
        Assert.Equal(1, successfulInner.CallCount);

        logger.Entries.Clear();
        var failure = new InvalidOperationException("expected failure");
        var failing = Assert.IsAssignableFrom<IManagedMethodBodyEmitter>(
            new ManagedMethodBodyDiagnosticDecorator(
                new RecordingBodyEmitter(failure),
                logger));

        var observed = Assert.Throws<InvalidOperationException>(() => failing.Emit(
            method,
            new ManagedMethodIdentity("Tests.Caller"),
            structured,
            roots,
            target,
            functionIndices));

        Assert.Same(failure, observed);
        Assert.Equal([4300, 4302], logger.Entries.Select(entry => entry.EventId.Id));
        Assert.Same(failure, logger.Entries[1].Exception);
        Assert.Throws<ArgumentNullException>(() => successful.Emit(
            method,
            new ManagedMethodIdentity("Tests.Caller"),
            null!,
            roots,
            target,
            functionIndices));
    }

    [Fact]
    public void BodyKeyUsesConstructedIdentityWhenPresent()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(ConstructorKey);
        var header = new StructuredMethodHeader(method, null, 0, [], [], []);
        var instance = new MethodInstanceModel(
            method,
            CliTypeIdentity.Named(Assembly, "Test", "Constructed", isValueType: false),
            [],
            method.Signature);

        Assert.Equal(ConstructorKey.ToString(), ManagedMethodBodyKey.Resolve(header));
        Assert.Equal(
            instance.CanonicalName,
            ManagedMethodBodyKey.Resolve(header with { MethodInstance = instance }));
        Assert.Throws<ArgumentNullException>(() =>
            ManagedMethodBodyKey.Resolve((StructuredMethodHeader)null!));
    }

    [Fact]
    public void RealMethodBodyEmissionPreservesWasmAndMetrics()
    {
        var program = new FakeProgram();
        var layouts = new RecordingLayoutProvider();
        var imports = WasmRuntimeImports.CreateCatalog();
        var types = CreateArgumentSignatureTypes(program);
        var exceptions = new ImplicitExceptionEmitter(layouts);
        var exceptionPayloadBlocks = new ExceptionPayloadBlockEmitter(layouts);
        var frameEntry = CreateMethodFrameEntry(program, layouts, imports);
        var frameExit = CreateMethodFrameExit(imports);
        var addresses = CreateAddressInstructions(layouts);
        var returnEmitter = new ExceptionAndReturnEmitter(layouts, imports,
            new RuntimeThrowEmitter(exceptions, CreateFilterEnvironmentRoots(layouts), addresses),
            frameExit,
            new NetWasm.Compiler.Wasm.Emission.StructResults.ValueTypeReturnConventionFactory(new NetWasm.Compiler.Wasm.Emission.StructResults.NullStructResultClassifier(), new NetWasm.Compiler.Wasm.Emission.StructResults.StructResultEmitter(layouts), layouts, new SmallValueCopyEmitter(new BulkValueCopyEmitter(layouts))),
            TestExceptionFrames.Steps(layouts, imports));
        var dispatcher = new CilInstructionDispatcher(new InstructionCommandRegistry(
            returnEmitter.Commands,
            [CilOperation.Return]),
            new RecordingRootPublicationEmitter(_ => { }),
            new RecordingStackStorageAnchorEmitter(_ => { }));
        var heap = new RecordingHeapSampler(100, 200);
        var emitter = new ManagedMethodBodyEmitter(
            new ManagedMethodEmitter(
                layouts,
                new ManagedMethodFunctionTypeResolver(),
                CreateValueFrameLayoutPlanner(program, layouts),
                new FilterEnvironmentLayoutPlanner(
                    layouts,
                    layouts,
                    CreateArgumentTypes(program),
                    types,
                    ExceptionGroupShapes.Captures()),
                ExceptionGroupShapes.Enumerator(),
                frameEntry,
                new GeneratedFunctionWriterFactory(),
                new InstructionCountingWriterFactory(new NoIntegerConstantLog()), TerminalBranchValueFramePlannerFactory.Create(CreateArgumentSignatureTypes(program)),
                new ArrayMetadataCachingPlanner(types, UnmarkedOrigins.Instance, new RepeatedArrayStoreFinder(new RepeatedCodeReader(), new LoopArrayReadFinder()), new ArrayFirstAccessFinder(), new ArrayLoopEntryReadFinder()),
                new ArrayLoopEntrySnapshotPlanner(new HeldArraySnapshotFinder(CallingInstructionClassifier.Instance)),
                new ArrayLengthRunPlanner(types, UnmarkedOrigins.Instance),
                new ArrayMetadataSnapshotEmitter(layouts, layouts, new RectangularArrayLayoutProvider(layouts, layouts), new ArrayMetadataReadEmitter(layouts, layouts), addresses),
                new ArrayStoreCheckPlanner(types, new ExactArrayStoreAnalysisFactory().Create(new UnusedTypeDefinitionResolver(), new UnusedFieldRepository())),
                ScalarCallLifetimePlannerFactory.Create(new ControlFlowGraphBuilderFactory().Create(),
                    new ControlFlowNaturalLoopAnalyzer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())),
                    CallingInstructionClassifier.Instance),
                new AuthoritativeRootSourceSelector(new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()), new RootValueElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()), new DeferredRootSelector()), new AuthoritativeRootLayoutPlanner(), new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()),
                new RootFrameEntryClearPlanner(new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()), layouts, new DeferredRootSelector()),
                LazyRootFramePlannerFactory.Create(new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()),
                    new FallbackPublicationClassifier()),
                new RootValueElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()),
                new LoopRootPublicationPlanner(new StructuredBlockPredecessorReader(), new FallbackPublicationClassifier()),
                new ValueFrameReferenceMapPlanner(layouts, layouts, CreateArgumentSignatureTypes(program)),
                new LaneRootExcluder(new RootSourceRemover(new NetWasm.Compiler.GarbageCollection.RootSlotAllocator()), new UnwrittenStackValueFinder()),
                new FrameRootExcluder(new RootSourceRemover(new NetWasm.Compiler.GarbageCollection.RootSlotAllocator())),
                TestExceptionFrames.Strategies(layouts, imports), new LandingPadRestorePlanner(new AnyProtectedCodeThrows()),
                new EmittedCallSiteReader(new WasmIndexOperandScanner()), new NoReturnBufferLocal(),
                new BlockFrameAddressPlanner(new FrameLocalUseReader(), new PublishedLocalReader(), new StructuredLoopDepthMeasurer()),
                new StringAllocationFinder(new FakeIntrinsics())),
            new ManagedMethodSequenceEmitter(
                layouts,
                new ExceptionRegionEmitter(
                    new AnyProtectedCodeThrows(),
                    new UnthrownRegionEmitter(new ProtectedPartsEmitter(), new NormalContinuationEmitter()),
                    new RuntimeThrownRegionEmitter(
                        layouts,
                        exceptionPayloadBlocks,
                        TestExceptionFrames.Steps(layouts, imports),
                        new PassThroughCatchLocalFinder(),
                        new ProtectedPartsEmitter(),
                        new NormalContinuationEmitter(),
                        imports)),
                new StructuredControlFlowEmitter(
                    new StructuredConditionValueEmitter(layouts),
                    new ControlFlowDispatcherEmitter(
                        DispatcherFixtures.Planner()),
                    new ArrayLoopEntrySnapshotEmitter(new ArrayMetadataSnapshotEmitter(layouts, layouts, new RectangularArrayLayoutProvider(layouts, layouts), new ArrayMetadataReadEmitter(layouts, layouts), addresses)),
                    new ArrayLoopEntryNullCheckEmitter(addresses, new ImplicitExceptionEmitter(layouts), new ArrayMetadataReadEmitter(layouts, layouts)),
                    new LazyRootFrameEmitter(layouts, WasmRuntimeImports.CreateCatalog()),
                    new LoopRootPublicationEmitter(layouts, new RootSourceLocalFinder(layouts))),
                new StructuredLeaveEmitter(),
                new BranchComparisonEmitter(
                    layouts,
                    new NetWasm.Compiler.ControlFlow.StackTypeCompatibilityValidator()),
                dispatcher,
                new StackTraceFrameLocationEmitter(imports),
                new ManagedAggregateValueInstructionEmitter(
                    layouts,
                    new ValueFrameAddressEmitter(layouts)),
                new ManagedAggregateValueReloadEmitter(
                    layouts,
                    new ValueFrameAddressEmitter(layouts)),
                CreateTerminalBranchValueFrames(program, layouts, imports),
                new ScalarCallPreservationEmitter(layouts, new ValueFrameAddressEmitter(layouts)),
                new NetWasm.Compiler.Wasm.Emission.Instructions.ProofVerification.ProofVerificationRequestFactory(
                    new NetWasm.Compiler.Wasm.Emission.Instructions.ProofVerification.RuledOutExceptionReader()),
                new BlockFrameAddressEmitter(new ValueFrameAddressEmitter(layouts))),
            new StackTraceMethodIdProvider(),
            heap,
            AddressTakenScalarPromotionPlannerFactory.Create(),
            new RecordingAggregatePromotionPlanner(
                AddressTakenAggregatePromotionPlan.Empty),
            new RecordingManagedByRefPromotionPlanner(
                ManagedByRefAggregatePromotionPlan.Empty),
            new RecordingValuePlanBuilder());
        var method = program.GetMethod(ConstructorKey);
        var structured = Structure(program, method, I(0, CilOperation.Return));
        var roots = new MethodRootMap(ConstructorKey, [], []);

        var body = emitter.Emit(
            method,
            new ManagedMethodIdentity("Tests.Caller"),
            structured,
            roots,
            CreateInstructionModuleTarget(program) with
            {
                CollectManagedMethodMemoryMetrics = true,
            },
            CreateFunctionIndexResolver(program));

        Assert.NotEmpty(body.Body);
        Assert.True(body.WasmInstructionCount > 0);
        Assert.True(body.CompileDurationTicks > 0);
        Assert.Equal(200, body.PeakObservedManagedMemoryBytes);
        Assert.Equal(2, heap.CallCount);
        Assert.Equal(1, body.OriginalBlockEmissionCounts[0]);
        Assert.Equal(ConstructorKey.ToString(), body.MethodKey);
        Assert.Same(FilterEnvironmentLayout.Empty, body.FilterEnvironment);
    }

    private sealed class RecordingMethodEmitter(
        ManagedMethodEmission result,
        bool invokeBody = true) :
        IManagedMethodEmitter
    {
        public MethodDefinitionModel? Method { get; private set; }

        public StructuredMethod? Structured { get; private set; }

        public NativeImportLookups? NativeImports { get; private set; }

        public MemberExecutionReads? MemberExecution { get; private set; }

        public ManagedByRefMethodEffects? ByRefEffects { get; private set; }

        public MethodRootMap? RootMap { get; private set; }

        public AddressTakenScalarPromotionPlan? AddressTakenScalarPromotions
        { get; private set; }

        public AddressTakenAggregatePromotionPlan? AddressTakenAggregatePromotions
        { get; private set; }

        public ManagedByRefAggregatePromotionPlan? ManagedByRefAggregatePromotions
        { get; private set; }

        public ManagedAggregateSsaPlan? ManagedAggregateValues { get; private set; }

        public bool HoistArrayNullChecks { get; private set; }

        public bool CreatesBoundedArrays { get; private set; }

        public LoopRotationPolicy LoopRotation { get; private set; }

        public bool EliminateArrayStoreChecks { get; private set; }

        public ManagedMethodEmission Emit(
MethodDefinitionModel method,
ManagedMethodIdentity callerIdentity,
StructuredMethod structured,
            MethodRootMap rootMap,
            MethodInstanceModel? methodInstance,
            TracedMethod stackTraceMethod,
            RuntimeImportSelection runtimeImportSelection,
            Action<IWasmInstructionWriter, StructuredMethod, MethodEmissionContext> emitBody,
            NativeImportLookups? nativeImports = null,
            MemberExecutionReads? memberExecution = null,
            ManagedByRefMethodEffects? byRefEffects = null,
            NetWasm.Compiler.Wasm.Emission.AddressTakenValues.AddressTakenScalarPromotionPlan?
                addressTakenScalarPromotions = null,
            AddressTakenAggregatePromotionPlan? addressTakenAggregatePromotions = null,
            ManagedByRefAggregatePromotionPlan? managedByRefAggregatePromotions = null,
            ManagedAggregateSsaPlan? managedAggregateValues = null,
            BranchPrefixDuplicationPolicy branchPrefixDuplication = BranchPrefixDuplicationPolicy.Disabled,
            bool enableArrayMetadataCaching = false,
            ScalarCallPreservationPolicy scalarCallPreservation = ScalarCallPreservationPolicy.Disabled,
            bool hoistArrayNullChecks = false,
            LoopRotationPolicy loopRotation = LoopRotationPolicy.Disabled,
            bool eliminateArrayStoreChecks = false,
OptionalFunctionIndex managedThrowFunction = default,
            bool inlineSmallBlocks = false,
            bool inlineArrayData = false,
            bool conditionalAllocationRoots = false,
            bool reachesFilters = true,
            bool createsBoundedArrays = true)
        {
            Method = method;
            HoistArrayNullChecks = hoistArrayNullChecks;
            CreatesBoundedArrays = createsBoundedArrays;
            LoopRotation = loopRotation;
            EliminateArrayStoreChecks = eliminateArrayStoreChecks;
            Structured = structured;
            NativeImports = nativeImports;
            MemberExecution = memberExecution;
            ByRefEffects = byRefEffects;
            RootMap = rootMap;
            AddressTakenScalarPromotions = addressTakenScalarPromotions;
            AddressTakenAggregatePromotions = addressTakenAggregatePromotions;
            ManagedByRefAggregatePromotions = managedByRefAggregatePromotions;
            ManagedAggregateValues = managedAggregateValues;
            if (invokeBody)
            {
                emitBody(
                    new WasmInstructionWriter(new WasmBinaryWriter(new WasmBinaryBuffer())),
                    structured,
                    CreateMethodEmissionContext());
            }
            return result;
        }
    }

    private sealed class RecordingValuePlanBuilder(
        ManagedMethodValuePlan? result = null) : IManagedMethodValuePlanBuilder
    {
        public ManagedMethodValuePlanRequest? Request { get; private set; }

        public ManagedMethodValuePlan Build(ManagedMethodValuePlanRequest request)
        {
            Request = request;
            return result ?? ManagedMethodValuePlan.Unchanged(request.RootMap);
        }
    }

    private sealed class RecordingPromotionPlanner(
        AddressTakenScalarPromotionPlan result) :
        IAddressTakenScalarPromotionPlanner
    {
        public AddressTakenPromotionRequest? Request { get; private set; }

        public AddressTakenScalarPromotionPlan Plan(
            AddressTakenPromotionRequest request)
        {
            Request = request;
            return result;
        }
    }

    private sealed class RecordingAggregatePromotionPlanner(
        AddressTakenAggregatePromotionPlan result) :
        IAddressTakenAggregatePromotionPlanner
    {
        public AddressTakenPromotionRequest? Request { get; private set; }

        public AddressTakenAggregatePromotionPlan Plan(
            AddressTakenPromotionRequest request)
        {
            Request = request;
            return result;
        }
    }

    private sealed class RecordingManagedByRefPromotionPlanner(
        ManagedByRefAggregatePromotionPlan result) :
        IManagedByRefAggregatePromotionPlanner
    {
        public ManagedByRefAggregatePromotionRequest? Request { get; private set; }

        public ManagedByRefAggregatePromotionPlan Plan(
            ManagedByRefAggregatePromotionRequest request)
        {
            Request = request;
            return result;
        }
    }

    private sealed class RecordingSequenceEmitter(
        ImmutableDictionary<int, int> blockCounts) : IManagedMethodSequenceEmitter
    {
        public InstructionModuleTarget? Target { get; private set; }

        public IFunctionIndexResolver? FunctionIndices { get; private set; }

        public StructuredSequence? Sequence { get; private set; }

        public ManagedMethodSequenceEmission Emit(
            IWasmInstructionWriter code,
            StructuredMethod method,
            StructuredSequence sequence,
            MethodEmissionContext context,
            InstructionModuleTarget target,
            IFunctionIndexResolver functionIndices,
            int? loopBreakDepth = null,
            int? loopContinueDepth = null,
            int? exceptionLeaveDepth = null)
        {
            Target = target;
            FunctionIndices = functionIndices;
            Sequence = sequence;
            return new(blockCounts);
        }
    }

    private sealed class RecordingBodyEmitter(Exception? failure = null) :
        IManagedMethodBodyEmitter
    {
        public int CallCount { get; private set; }

        public ManagedMethodBodyEmission Emit(
MethodDefinitionModel method,
ManagedMethodIdentity callerIdentity,
StructuredMethod structured,
            MethodRootMap rootMap,
            InstructionModuleTarget target,
            IFunctionIndexResolver functionIndices,
            MethodInstanceModel? methodInstance = null)
        {
            CallCount++;
            if (failure is not null)
            {
                throw failure;
            }

            return new(
                [],
                0,
                0,
                0,
                "emitted",
                FilterEnvironmentLayout.Empty,
                []);
        }
    }

    private sealed class RecordingHeapSampler(params long[] samples) :
        IManagedHeapSampler
    {
        private readonly Queue<long> _samples = new(samples);

        public int CallCount { get; private set; }

        public long Sample()
        {
            CallCount++;
            return _samples.Dequeue();
        }
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<LogEntry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entries.Add(new(eventId, exception));
    }

    private sealed record LogEntry(EventId EventId, Exception? Exception);
}
