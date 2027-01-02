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
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;
using NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

public sealed class ManagedMethodEmitterTests
{
    // A side of a branch that was to enter the root frame with its value frame enters only that one where the method has
    // no root.
    [Fact]
    public void ABranchSideOfAMethodWithoutRootsEntersNoRootFrame()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(EntryKey);
        var structured = Structure(program, method, I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(1, CilOperation.Return));
        structured = structured with
        {
            Header = structured.Header with { Locals = [CliValueKind.I8], LocalSignatureTypes = [CliTypeIdentity.FromStackKind(CliValueKind.I8)] },
        };
        var plan = new TerminalBranchValueFramePlan(new(new(0), StructuredBlockRole.Owner),
            StructuredSequence.Empty, StructuredSequence.Empty, true, [])
        { DefersRootFrame = true };
        var layout = new ValueFrameLayout(16, ImmutableDictionary<int, int>.Empty.Add(0, 0), [], [], []);
        var emitter = ThroughContract(CreateEmitter(program, new RecordingValueFramePlanner(layout), new RecordingBranchPlacement(plan), new RecordingFrameEntry()));
        MethodEmissionContext? bodyContext = null;

        emitter.Emit(method, new("Tests.Caller"), structured, new(EntryKey, [], []), null, default, default,
            (code, _, context) =>
            {
                bodyContext = context;
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
            }, branchPrefixDuplication: BranchPrefixDuplicationPolicy.Speed);

        Assert.Equal(plan with { DefersRootFrame = false }, bodyContext!.TerminalBranchValueFramePlacement!.Plan);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BranchPlacementReservesScalarShadowsButDefersTheValueFrame(bool enabled)
    {
        var program = new FakeProgram();
        var method = program.GetMethod(EntryKey);
        var structured = Structure(program, method, I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(1, CilOperation.Return));
        structured = structured with
        {
            Header = structured.Header with
            {
                Locals = [CliValueKind.I8],
                LocalSignatureTypes = [CliTypeIdentity.FromStackKind(CliValueKind.I8)],
            }
        };
        var layout = new ValueFrameLayout(16, ImmutableDictionary<int, int>.Empty.Add(0, 0), [], [], [0]);
        var plan = new TerminalBranchValueFramePlan(new(new(0), StructuredBlockRole.Owner),
            StructuredSequence.Empty, StructuredSequence.Empty, true, [0]);
        var placement = new RecordingBranchPlacement(plan);
        var frameEntry = new RecordingFrameEntry();
        var emitter = ThroughContract(CreateEmitter(program, new RecordingValueFramePlanner(layout), placement, frameEntry));
        MethodEmissionContext? bodyContext = null;

        emitter.Emit(method, new("Tests.Caller"), structured, new(EntryKey, [], []), null, default, default,
            (code, _, context) =>
            {
                bodyContext = context;
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
            }, branchPrefixDuplication: enabled ? BranchPrefixDuplicationPolicy.Speed : BranchPrefixDuplicationPolicy.Disabled);

        Assert.NotNull(bodyContext);
        Assert.Equal(enabled ? 1 : 0, placement.Calls);
        Assert.Equal(enabled ? 0 : layout.Size, frameEntry.Context!.ValueLayout.Size);
        Assert.Equal(enabled ? 0 : layout.Size, bodyContext.ValueLayout.Size);
        if (enabled)
        {
            Assert.NotNull(bodyContext.TerminalBranchValueFramePlacement);
            Assert.Same(plan, bodyContext.TerminalBranchValueFramePlacement.Plan);
            Assert.Equal(layout, bodyContext.TerminalBranchValueFramePlacement.FramedLayout);
            Assert.Contains(0, bodyContext.AddressTakenScalarPromotions.ShadowLocals.Keys);
            Assert.NotEqual(bodyContext.LocalBase, bodyContext.AddressTakenScalarPromotions.ShadowLocals[0]);
            Assert.Empty(bodyContext.ValueLayout.SpilledScalarLocals);
        }
        else
        {
            Assert.Null(bodyContext.TerminalBranchValueFramePlacement);
            Assert.Empty(bodyContext.AddressTakenScalarPromotions.ShadowLocals);
            Assert.Contains(0, bodyContext.ValueLayout.SpilledScalarLocals);
        }
    }

    [Fact]
    public void MemberExecutionPlanReachesFramePlanningAndPreservesItsResultOffsets()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(EntryKey);
        var structured = Structure(program, method,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(1, CilOperation.Return));
        var plan = MemberExecutionReads.Of(MemberExecutionPlan.Empty with { MethodInvokers = [EntryKey] });
        var expectedLayout = new ValueFrameLayout(32, [], [], [], [])
        {
            MemberScratchOffsets = ImmutableDictionary<int, int>.Empty.Add(7, 8),
        };
        var valueFrames = new RecordingValueFramePlanner(expectedLayout);
        var emitter = ThroughContract(CreateEmitter(program, valueFrames));
        MethodEmissionContext? emittedContext = null;

        var emission = emitter.Emit(
            method,
            new ManagedMethodIdentity("Tests.Caller"),
            structured,
            new MethodRootMap(EntryKey, [], []),
            null,
            default,
            new RuntimeImportSelection(WasmModuleProfile.CoreApplication,
                IncludeTerminalExceptionReporter: true),
            (code, _, context) =>
            {
                emittedContext = context;
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
            },
            memberExecution: plan);

        Assert.Same(plan, valueFrames.MemberExecution);
        Assert.Equal(structured, valueFrames.Method);
        Assert.NotNull(emittedContext);
        Assert.Equal(expectedLayout, emittedContext.ValueLayout);
        Assert.Equal(8, emittedContext.ValueLayout.MemberScratchOffsets[7]);
        Assert.Equal(32, emittedContext.ValueLayout.Size);
        Assert.NotEmpty(emission.Body);
    }

    [Fact]
    public void SeparateEmissionsUseSeparateMethodContextsAndStableBytes()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(EntryKey);
        var structured = Structure(
            program,
            method,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            I(1, CilOperation.Return));
        var roots = new MethodRootMap(
            EntryKey,
            [],
            []);
        var emitter = CreateEmitter(program);
        MethodEmissionContext? firstContext = null;
        MethodEmissionContext? secondContext = null;

        var first = EmitThroughContract(
            emitter,
            method,
            structured,
            roots,
            null,
            (code, _, context) =>
            {
                firstContext = context;
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.I32Constant,
                    WasmInstructionOperand.Signed(0)));
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.Return));
            });
        var second = EmitThroughContract(
            emitter,
            method,
            structured,
            roots,
            null,
            (code, _, context) =>
            {
                secondContext = context;
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.I32Constant,
                    WasmInstructionOperand.Signed(0)));
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.Return));
            });

        Assert.NotSame(firstContext, secondContext);
        Assert.Equal(first.Body, second.Body);
        Assert.Same(FilterEnvironmentLayout.Empty, first.FilterEnvironment);
        Assert.Same(FilterEnvironmentLayout.Empty, second.FilterEnvironment);
    }

    // An emission names the call of the program as read each of its calls makes, 0 for a call emission adds; one whose
    // calls make none names none.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnEmissionNamesTheSitesOfItsCalls(bool keyed)
    {
        var program = new FakeProgram();
        var method = program.GetMethod(EntryKey);
        var structured = Structure(program, method, I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(1, CilOperation.Return));

        var emission = EmitThroughContract(CreateEmitter(program), method, structured, new MethodRootMap(EntryKey, [], []), null,
            (code, _, _) =>
            {
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(3)) with
                {
                    CallSite = keyed ? 7 : 0,
                });
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(4)));
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.Return));
            });

        Assert.Equal(keyed ? [7, 0] : [], emission.CallSites);
    }

    [Fact]
    public void UsesConstructedSignatureAndBoundaryWhenRootsArePresent()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(ConstructorKey);
        var structured = Structure(
            program,
            method,
            I(0, CilOperation.Return));
        var roots = new MethodRootMap(
            ConstructorKey,
            ImmutableDictionary<RootSource, int>.Empty.Add(
                new RootSource(RootSourceKind.Local, 0),
                0),
            []);
        var instance = new MethodInstanceModel(
            method,
            CliTypeIdentity.Named(Assembly, "Test", "Constructed", isValueType: false),
            [],
            method.Signature);

        var result = EmitThroughContract(
            CreateEmitter(program),
            method,
            structured,
            roots,
            instance,
            static (code, _, _) => code.Write(
                WasmInstruction.NoOperand(WasmOpcodes.Unreachable)));

        Assert.NotEmpty(result.Body);
        Assert.True(result.WasmInstructionCount > 0);
    }

    // A struct the classifier does not return in results, or with no classifier at all, is written to a buffer the
    // caller passes first, ahead of the arguments.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReservesManagedAddressForValueTypeReturn(bool classified)
    {
        var program = new FakeProgram();
        var valueType = CliTypeIdentity.Named(
            Assembly,
            "Test",
            "Result",
            isValueType: true);
        var method = program.GetMethod(ConstructorKey) with
        {
            Signature = MethodSignatureModel.Create(valueType),
        };
        var structured = Structure(
            program,
            method,
            I(0, CilOperation.DefaultValue, new CilOperand.TypeIdentity(valueType)),
            I(1, CilOperation.Return));

        var result = EmitThroughContract(
            CreateEmitter(program, structResults: classified ? new ReturnsNoneInResults() : null),
            method,
            structured,
            new MethodRootMap(ConstructorKey, [], []),
            null,
            static (code, _, _) => code.Write(
                WasmInstruction.NoOperand(WasmOpcodes.Unreachable)));

        Assert.NotEmpty(result.Body);
    }

    private sealed class ReturnsNoneInResults : IStructResultClassifier
    {
        public StructResultShape? Classify(CliTypeIdentity type) => null;
    }

    [Fact]
    public void AnExceptionPayloadTakesACellFrameNotASlotOfTheMethodFrame()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(EntryKey);
        var group = new StructuredExceptionGroup(new(0), null, 0, 1, [], [], [], null, null);
        var structured = Structure(program, method,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(1, CilOperation.Return)) with
        {
            TopLevelExceptionGroups = [group.Id],
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty.Add(group.Id, group),
        };
        var calls = 0;
        EmitThroughContract(CreateEmitter(program), method, structured,
            new MethodRootMap(EntryKey, [], []), null, (code, _, context) =>
            {
                calls++;
                Assert.Equal(0, context.RootSlotCount);
                Assert.True(context.ExceptionCellFrames.ContainsKey(group.Id));
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
            });
        Assert.Equal(1, calls);
    }

    // An argument read in place has no address, so a filter environment that captured it would copy from one of its fields.
    [Fact]
    public void TheFilterEnvironmentIsPlannedWithoutTheRootsOfAnArgumentReadInPlace()
    {
        var program = new FakeProgram();
        var method = program.GetMethod(EntryKey);
        var structured = Structure(program, method,
            I(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)), I(1, CilOperation.Return));
        RootSource inPlace = new(RootSourceKind.Argument, 0, 8);
        RootSource kept = new(RootSourceKind.Argument, 1);
        var roots = new MethodRootMap(EntryKey,
            ImmutableDictionary<RootSource, int>.Empty.Add(inPlace, 0).Add(kept, 1),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(1, new(1, [inPlace, kept], [])));
        var filters = new RecordingFilterEnvironments();

        EmitThroughContract(
            CreateEmitter(program, frames: new RecordingFrameEntry(), filterEnvironments: filters, fieldArguments: new ConfinesTheFirstArgument()),
            method, structured, roots, null, (code, _, _) => code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable)));

        Assert.NotNull(filters.Roots);
        Assert.Equal([kept], filters.Roots.Safepoints[1].Roots);
    }

    private sealed class RecordingFilterEnvironments : IFilterEnvironmentLayoutPlanner
    {
        public MethodRootMap? Roots { get; private set; }

        public FilterEnvironmentLayout Create(StructuredMethod method, ValueFrameLayout valueLayout, MethodRootMap rootMap)
        {
            Roots = rootMap;
            return FilterEnvironmentLayout.Empty;
        }
    }

    private sealed class ConfinesTheFirstArgument : IFieldArgumentPlanner
    {
        public FieldArgumentPlan Plan(StructuredMethod method, MethodDefinitionModel definition, MethodSignatureModel signature,
            StructResultShape? returnShape, IReadOnlySet<int> laneLocals, IReadOnlySet<int> ownedStores) =>
            new([0, 1], ImmutableDictionary<int, FieldArgument>.Empty, ImmutableDictionary<int, FieldArgument>.Empty, [],
                ImmutableDictionary<int, (int, CliValueKind)>.Empty, ImmutableDictionary<(int, int), int>.Empty, [],
                ImmutableDictionary<int, int>.Empty, [0]);
    }

    private static IManagedMethodEmitter ThroughContract(IManagedMethodEmitter emitter) => emitter;

    private static ManagedMethodEmitter CreateEmitter(
        FakeProgram program,
        IValueFrameLayoutPlanner? valueFrames = null,
        ITerminalBranchValueFramePlanner? branchFrames = null,
        IMethodFrameEntryEmitter? frames = null,
        IStructResultClassifier? structResults = null,
        IFilterEnvironmentLayoutPlanner? filterEnvironments = null,
        IFieldArgumentPlanner? fieldArguments = null)
    {
        var layouts = new RecordingLayoutProvider();
        var imports = WasmRuntimeImports.CreateCatalog();
        var types = CreateArgumentSignatureTypes(program);
        var frameEntry = frames ?? CreateMethodFrameEntry(program, layouts, imports);
        return new ManagedMethodEmitter(
            layouts,
            new ManagedMethodFunctionTypeResolver(),
            valueFrames ?? CreateValueFrameLayoutPlanner(program, layouts),
            filterEnvironments ?? new FilterEnvironmentLayoutPlanner(
                layouts,
                layouts,
                CreateArgumentTypes(program),
                types,
                ExceptionGroupShapes.Captures()),
            ExceptionGroupShapes.Enumerator(),
            frameEntry,
            new GeneratedFunctionWriterFactory(),
            new InstructionCountingWriterFactory(new NoIntegerConstantLog()), branchFrames ?? TerminalBranchValueFramePlannerFactory.Create(CreateArgumentSignatureTypes(program)),
            new ArrayMetadataCachingPlanner(types, UnmarkedOrigins.Instance, new RepeatedArrayStoreFinder(new RepeatedCodeReader(), new LoopArrayReadFinder()), new ArrayFirstAccessFinder(), new ArrayLoopEntryReadFinder()),
            new ArrayLoopEntrySnapshotPlanner(new HeldArraySnapshotFinder(NetWasm.Compiler.Wasm.Emission.CallLifetimes.CallingInstructionClassifier.Instance)),
            new ArrayLengthRunPlanner(types, UnmarkedOrigins.Instance),
            new ArrayMetadataSnapshotEmitter(layouts, layouts, new RectangularArrayLayoutProvider(layouts, layouts), new ArrayMetadataReadEmitter(layouts, layouts), CreateAddressInstructions(layouts)),
            new ArrayStoreCheckPlanner(types, new ExactArrayStoreAnalysisFactory().Create(new UnusedTypeDefinitionResolver(), new UnusedFieldRepository())),
            new EmptyFloatingCallPlanner(), new AuthoritativeRootSourceSelector(new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()), new RootValueElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()), new DeferredRootSelector()), new AuthoritativeRootLayoutPlanner(),
            new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()),
                new RootFrameEntryClearPlanner(new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()), layouts, new DeferredRootSelector()),
                LazyRootFramePlannerFactory.Create(new RootClearElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()),
                    new FallbackPublicationClassifier()),
                new RootValueElisionPlanner(new StructuredBlockPredecessorReader(), new DeferredRootSelector()),
                new LoopRootPublicationPlanner(new StructuredBlockPredecessorReader(), new FallbackPublicationClassifier()),
            new ValueFrameReferenceMapPlanner(layouts, layouts, types),
            new LaneRootExcluder(new RootSourceRemover(new NetWasm.Compiler.GarbageCollection.RootSlotAllocator()), new UnwrittenStackValueFinder()),
                new FrameRootExcluder(new RootSourceRemover(new NetWasm.Compiler.GarbageCollection.RootSlotAllocator())),
            TestExceptionFrames.Strategies(layouts, WasmRuntimeImports.CreateCatalog()), new LandingPadRestorePlanner(new AnyProtectedCodeThrows()),
            new EmittedCallSiteReader(new WasmIndexOperandScanner()), new NoReturnBufferLocal(),
            new BlockFrameAddressPlanner(new FrameLocalUseReader(), new PublishedLocalReader(), new StructuredLoopDepthMeasurer()),
            new StringAllocationFinder(new FakeIntrinsics()), structResults: structResults,
            fieldArgumentPlanner: fieldArguments);
    }

    private sealed class EmptyFloatingCallPlanner : IScalarCallLifetimePlanner
    {
        public ScalarCallLifetimePlan Plan(StructuredMethod method, ScalarCallPreservationPolicy policy) => ScalarCallLifetimePlan.Empty;
    }

    private sealed class RecordingBranchPlacement(TerminalBranchValueFramePlan plan) : ITerminalBranchValueFramePlanner
    {
        public int Calls { get; private set; }

        public TerminalBranchValueFramePlan? Plan(StructuredMethod method, ValueFrameLayout layout, MethodRootMap roots,
            bool copyTails)
        {
            Calls++;
            return plan;
        }
    }

    private sealed class RecordingFrameEntry : IMethodFrameEntryEmitter
    {
        public MethodEmissionContext? Context { get; private set; }

        public void Emit(IWasmInstructionWriter code, StructuredMethodHeader header, MethodEmissionContext context) => Context = context;
    }

    private sealed class RecordingValueFramePlanner(ValueFrameLayout result) : IValueFrameLayoutPlanner
    {
        public MemberExecutionReads? MemberExecution { get; private set; }
        public StructuredMethod? Method { get; private set; }

        public ValueFrameLayout Create(
            StructuredMethod method,
            NativeImportLookups? nativeImports = null,
            MemberExecutionReads? memberExecution = null,
            ManagedByRefMethodEffects? byRefEffects = null,
            NetWasm.Compiler.Wasm.Emission.AddressTakenValues.AddressTakenScalarPromotionPlan?
                addressTakenScalarPromotions = null,
            NetWasm.Compiler.Wasm.Emission.AddressTakenValues.AddressTakenAggregatePromotionPlan?
                addressTakenAggregatePromotions = null,
            NetWasm.Compiler.Wasm.Emission.CallLifetimes.ScalarCallLifetimePlan?
                scalarCallLifetimes = null,
            ReturnBufferLocal? returnBufferLocal = null,
            StructConventionStorage? structConventions = null)
        {
            Method = method;
            MemberExecution = memberExecution;
            return result;
        }
    }

    private delegate ManagedMethodEmission MethodEmitterCall(
        IManagedMethodEmitter emitter,
        MethodDefinitionModel method,
        StructuredMethod structured,
        MethodRootMap rootMap,
        MethodInstanceModel? methodInstance,
        Action<IWasmInstructionWriter, StructuredMethod, MethodEmissionContext> emitBody);

    private static readonly MethodEmitterCall EmitThroughContract =
        static (emitter, method, structured, rootMap, methodInstance, emitBody) =>
            emitter.Emit(
                method,
                new ManagedMethodIdentity("Tests.Caller"),
                structured,
                rootMap,
                methodInstance,
                default,
                new RuntimeImportSelection(
                    WasmModuleProfile.CoreApplication,
                    IncludeTerminalExceptionReporter: true),
                emitBody);
}
