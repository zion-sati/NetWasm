// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class RootPublicationEmitterTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, true, false)]
    [InlineData(WasmTarget.Wasm64, true, false)]
    [InlineData(WasmTarget.Wasm32, false, false)]
    [InlineData(WasmTarget.Wasm64, false, false)]
    [InlineData(WasmTarget.Wasm32, true, true)]
    [InlineData(WasmTarget.Wasm64, true, true)]
    public void UnchangedValueProofNeverSkipsDeadClearsOrConstructorPublication(
        WasmTarget target, bool live, bool constructor)
    {
        var source = new RootSource(RootSourceKind.Argument, 0);
        var context = CreateMethodEmissionContext() with
        {
            RootMap = new(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(source, 0),
                ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0,
                    new(0, live ? [source] : [], constructor ? [source] : []))),
            RootValueElisions = ImmutableDictionary<int, RootSlotSet>.Empty.Add(0, RootSlotSet.Of(1, [0])),
        };
        var code = new RecordingInstructionWriter();
        CreateEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target)))
            .Emit(CreateInstructionRequest(CilOperation.Call, context: context), code, constructor);
        if (live && !constructor) Assert.Empty(code.ToInstructions());
        else Assert.Single(code.ToInstructions(), instruction => instruction.Opcode ==
            (target == WasmTarget.Wasm32 ? WasmOpcodes.I32Store : WasmOpcodes.I64Store));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm64, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void KnownZeroProofSkipsOnlyInactiveSlots(WasmTarget target, bool live)
    {
        var source = new RootSource(RootSourceKind.Local, 0);
        var context = CreateMethodEmissionContext() with
        {
            RootMap = new(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(source, 0),
                ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new(0, live ? [source] : [], []))),
            RootClearElisions = ImmutableDictionary<(int, bool), RootSlotSet>.Empty.Add((0, false), RootSlotSet.Of(1, [0])),
        };
        var code = new RecordingInstructionWriter();
        CreateEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target)))
            .Emit(CreateInstructionRequest(CilOperation.Call, context: context), code);
        if (!live) Assert.Empty(code.ToInstructions());
        else Assert.Single(code.ToInstructions(), instruction => instruction.Opcode ==
            (target == WasmTarget.Wasm32 ? WasmOpcodes.I32Store : WasmOpcodes.I64Store));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, true)]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm64, false)]
    public void AuthoritativeLiveReferencesNeedNoCopyButDeadOnesAreCleared(WasmTarget target, bool live)
    {
        var source = new RootSource(RootSourceKind.Local, 0);
        var slots = ImmutableDictionary<RootSource, int>.Empty.Add(source, 0);
        var context = CreateMethodEmissionContext() with
        {
            RootMap = new(EntryKey, slots, ImmutableDictionary<int, SafepointRootMap>.Empty
                .Add(0, new(0, live ? [source] : [], []))),
            AuthoritativeRootSlots = slots,
        };
        var code = new RecordingInstructionWriter();
        CreateEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target)))
            .Emit(CreateInstructionRequest(CilOperation.Call, context: context), code);
        if (live) Assert.Empty(code.ToInstructions());
        else
        {
            var instructions = code.ToInstructions();
            Assert.Single(instructions.Where(i => i.Opcode ==
                (target == WasmTarget.Wasm32 ? WasmOpcodes.I32Store : WasmOpcodes.I64Store)));
            Assert.Contains(instructions, i => i.Opcode ==
                (target == WasmTarget.Wasm32 ? WasmOpcodes.I32Constant : WasmOpcodes.I64Constant));
        }
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnAnchorPublishesTheBackingAddressItHoldsAndReadsNothingThroughIt(WasmTarget target)
    {
        var source = new RootSource(RootSourceKind.StackStorageAnchor, 0);
        var context = CreateMethodEmissionContext() with
        {
            AnchorLocals = ImmutableDictionary<int, int>.Empty.Add(0, 100),
            RootMap = new(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(source, 0),
                ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new(0, [source], [])))
            {
                AnchorPlan = new([new(new(StackStorageLocationKind.EvaluationStack, 0),
                    CliTypeIdentity.Named(Assembly, "Tests", "Pair", true))], []),
            },
        };
        var request = CreateInstructionRequest(CilOperation.Call, context: context);
        var code = new RecordingInstructionWriter();
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        CreateEmitter(layouts).Emit(request, code);
        var instructions = code.ToInstructions();
        Assert.DoesNotContain(instructions, instruction => instruction.Opcode is WasmOpcodes.If or
            WasmOpcodes.I32Load or WasmOpcodes.I64Load);
        Assert.Single(instructions, instruction => instruction.Opcode == WasmOpcodes.LocalGet &&
            instruction.Operand == WasmInstructionOperand.Unsigned(100));
        Assert.Single(instructions, instruction => instruction.Opcode ==
            (target == WasmTarget.Wasm64 ? WasmOpcodes.I64Store : WasmOpcodes.I32Store));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ManagedReference)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ManagedReference)]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ValueType)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ValueType)]
    [InlineData(WasmTarget.Wasm32, CliValueKind.ManagedAddress)]
    [InlineData(WasmTarget.Wasm64, CliValueKind.ManagedAddress)]
    public void CapturedVariablesPublishCurrentEnvironmentStorageInsteadOfStaleParentLocals(WasmTarget target, CliValueKind kind)
    {
        var pointerSize = WasmTargetLayout.For(target).AddressSize;
        var pair = CliTypeIdentity.Named(Assembly, "Tests", "Pair", true);
        var type = kind == CliValueKind.ManagedAddress ? CliTypeIdentity.ManagedByReference(pair) :
            kind == CliValueKind.ValueType ? pair : CliTypeIdentity.FromStackKind(kind);
        var slot = new CapturedSlot(false, 0);
        var source = new RootSource(kind == CliValueKind.ManagedAddress ? RootSourceKind.ManagedAddressLocal : RootSourceKind.Local,
            0, kind == CliValueKind.ValueType ? pointerSize : -1);
        var context = CreateMethodEmissionContext() with
        {
            LocalBase = 8,
            ValueFrame = 90,
            RootMap = new(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(source, 0),
                ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new(0, [source], []))),
            FilterEnvironment = new(32, 0, 0, ImmutableDictionary<CapturedSlot, FilterCapture>.Empty.Add(slot,
                new(slot, type, 16, []))),
        };
        var code = new RecordingInstructionWriter();
        var request = CreateInstructionRequest(CilOperation.Call, context: context);
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        CreateEmitter(layouts).Emit(request, code);
        var instructions = code.ToInstructions();
        Assert.DoesNotContain(instructions, instruction => instruction.Opcode == WasmOpcodes.LocalGet &&
            instruction.Operand == WasmInstructionOperand.Unsigned(8));
        Assert.Contains(instructions, instruction => instruction.Opcode == WasmOpcodes.LocalGet &&
            instruction.Operand == WasmInstructionOperand.Unsigned(90));
        var loads = instructions.Where(instruction => instruction.Opcode ==
            (target == WasmTarget.Wasm64 ? WasmOpcodes.I64Load : WasmOpcodes.I32Load)).ToArray();
        // A captured reference or byref is read from its environment slot; a value's reference from its offset.
        Assert.Equal(kind == CliValueKind.ValueType ? (uint)pointerSize : 0u, Assert.Single(loads).Operand.Offset);
    }

    // A lazily entered frame: a safepoint with a live root enters it first; one that only clears slots clears them only
    // in an entered frame; one with nothing to store writes nothing.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ALazyFrameIsEnteredWhereARootIsLiveAndClearedOnlyOnceEntered(WasmTarget target)
    {
        var live = new RootSource(RootSourceKind.Argument, 0);
        var other = new RootSource(RootSourceKind.Local, 0);
        var imports = WasmRuntimeImports.CreateCatalog();
        IReadOnlyList<WasmInstruction> Emit(ImmutableArray<RootSource> roots, bool knownZero, bool entered = false)
        {
            var context = CreateMethodEmissionContext() with
            {
                RootMap = new MethodRootMap(EntryKey,
                    ImmutableDictionary<RootSource, int>.Empty.Add(live, 0).Add(other, 1),
                    ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new(0, roots, []))),
                LazyRootFrame = new([], entered ? [0] : []),
                RootClearElisions = knownZero
                    ? ImmutableDictionary<(int, bool), RootSlotSet>.Empty.Add((0, false), RootSlotSet.Of(2, [0, 1]))
                    : ImmutableDictionary<(int, bool), RootSlotSet>.Empty,
            };
            var code = new RecordingInstructionWriter();
            CreateEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target))).Emit(
                CreateInstructionRequest(CilOperation.Call, context: context), code);
            return code.ToInstructions();
        }
        bool Enters(IReadOnlyList<WasmInstruction> instructions) => instructions.Any(instruction =>
            instruction.Opcode == WasmOpcodes.Call &&
            instruction.Operand.UnsignedValue == (uint)imports.Resolve(RuntimeImportSymbol.RootFrameEnter));

        var published = Emit([live], knownZero: false);
        Assert.True(Enters(published));
        Assert.Equal(WasmOpcodes.LocalGet, published[0].Opcode);

        var cleared = Emit([], knownZero: false);
        Assert.False(Enters(cleared));
        Assert.Equal(WasmOpcodes.If, cleared[target == WasmTarget.Wasm64 ? 3 : 1].Opcode);
        Assert.Equal(WasmOpcodes.End, cleared[^1].Opcode);
        Assert.Equal(2, cleared.Count(instruction => instruction.Opcode is WasmOpcodes.I32Store or WasmOpcodes.I64Store));

        Assert.Empty(Emit([], knownZero: true));

        // Where every path has entered the frame, the safepoint publishes as in a frame entered on entry.
        var entered = Emit([live], knownZero: false, entered: true);
        Assert.False(Enters(entered));
        Assert.DoesNotContain(entered, instruction => instruction.Opcode == WasmOpcodes.If);
        Assert.Equal(2, entered.Count(instruction => instruction.Opcode is WasmOpcodes.I32Store or WasmOpcodes.I64Store));
    }

    // A point that collects only by throwing to a handler leaves a deferrable root unpublished while its slot holds null:
    // a lazy frame is not entered for it and an entered one gets no store; where the slot may hold something else, the
    // root is published as usual.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void ADeferrableRootIsLeftUnpublishedOnlyWhileItsSlotHoldsNull(WasmTarget target)
    {
        var root = new RootSource(RootSourceKind.Local, 0);
        var imports = WasmRuntimeImports.CreateCatalog();
        IReadOnlyList<WasmInstruction> Emit(bool knownZero, bool entered)
        {
            var context = CreateMethodEmissionContext() with
            {
                RootMap = new MethodRootMap(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(root, 0),
                    ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new(0, [root], []) { Deferrable = [root] })),
                LazyRootFrame = new([], entered ? [0] : []),
                RootClearElisions = knownZero
                    ? ImmutableDictionary<(int, bool), RootSlotSet>.Empty.Add((0, false), RootSlotSet.Of(1, [0]))
                    : ImmutableDictionary<(int, bool), RootSlotSet>.Empty,
            };
            var code = new RecordingInstructionWriter();
            CreateEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target))).Emit(
                CreateInstructionRequest(CilOperation.Call, context: context), code);
            return code.ToInstructions();
        }
        bool Enters(IReadOnlyList<WasmInstruction> instructions) => instructions.Any(instruction =>
            instruction.Opcode == WasmOpcodes.Call &&
            instruction.Operand.UnsignedValue == (uint)imports.Resolve(RuntimeImportSymbol.RootFrameEnter));
        int Stores(IReadOnlyList<WasmInstruction> instructions) =>
            instructions.Count(instruction => instruction.Opcode is WasmOpcodes.I32Store or WasmOpcodes.I64Store);

        Assert.Empty(Emit(knownZero: true, entered: false));
        Assert.Empty(Emit(knownZero: true, entered: true));
        var published = Emit(knownZero: false, entered: false);
        Assert.True(Enters(published));
        Assert.Equal(1, Stores(published.SkipWhile(instruction => instruction.Opcode != WasmOpcodes.End).ToArray()));
        Assert.Equal(1, Stores(Emit(knownZero: false, entered: true)));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AFilterFuncletPublishesOnlyItsRootMapsSlots(WasmTarget target)
    {
        var source = new RootSource(RootSourceKind.Argument, 0);
        var context = CreateMethodEmissionContext() with
        {
            RootMap = new MethodRootMap(EntryKey,
                ImmutableDictionary<RootSource, int>.Empty.Add(source, 0),
                ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new(0, [source], []))),
            IsFilterFunclet = true,
        };
        var request = CreateInstructionRequest(CilOperation.Call, context: context);
        var code = new RecordingInstructionWriter();
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var emitter = CreateEmitter(layouts);
        emitter.Emit(request, code);
        var instructions = code.ToInstructions();
        Assert.Single(instructions.Where(
            instruction => instruction.Opcode is WasmOpcodes.I32Store or WasmOpcodes.I64Store));
        Assert.DoesNotContain(instructions, instruction => instruction.Opcode is WasmOpcodes.I32Add or WasmOpcodes.I64Add);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, WasmOpcodes.I32Store)]
    [InlineData(WasmTarget.Wasm64, WasmOpcodes.I64Store)]
    public void WritesEachActiveOrInactiveRootSlotExactlyOnce(
        WasmTarget target,
        byte expectedStore)
    {
        var active = new RootSource(RootSourceKind.Argument, 0);
        var inactive = new RootSource(RootSourceKind.Local, 0);
        var rootMap = new MethodRootMap(
            EntryKey,
            ImmutableDictionary<RootSource, int>.Empty
                .Add(active, 0)
                .Add(inactive, 1),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(
                0,
                new SafepointRootMap(0, [active], [])));
        var context = CreateMethodEmissionContext() with { RootMap = rootMap };
        var request = CreateInstructionRequest(CilOperation.Call, context: context);
        var code = new RecordingInstructionWriter();

        CreateEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target)))
            .Emit(request, code);

        var instructions = code.ToInstructions();
        Assert.Equal(2, instructions.Count(instruction => instruction.Opcode == expectedStore));
        Assert.Equal(3, instructions.Count(instruction => instruction.Opcode == WasmOpcodes.LocalGet));
        var expectedZero = target == WasmTarget.Wasm64
            ? WasmInstructionOperand.Signed64(0)
            : WasmInstructionOperand.Signed(0);
        Assert.Contains(instructions, instruction =>
            instruction.Opcode == (target == WasmTarget.Wasm64
                ? WasmOpcodes.I64Constant
                : WasmOpcodes.I32Constant) &&
            instruction.Operand == expectedZero);
    }

    [Fact]
    public void PublishesNormalAndConstructorRootSets()
    {
        var argument = new RootSource(RootSourceKind.Argument, 0);
        var allocation = new RootSource(RootSourceKind.AllocationTemporary, 0);
        var rootMap = new MethodRootMap(
            EntryKey,
            ImmutableDictionary<RootSource, int>.Empty
                .Add(argument, 0)
                .Add(allocation, 1),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(
                0,
                new SafepointRootMap(0, [argument], [argument, allocation])));
        var context = CreateMethodEmissionContext() with { RootMap = rootMap };
        var normal = CreateInstructionRequest(
            CilOperation.Call,
            context: context);
        var constructor = CreateInstructionRequest(
            CilOperation.NewObject,
            context: context);
        var emitter = CreateEmitter();
        var normalCode = new RecordingInstructionWriter();
        var constructorCode = new RecordingInstructionWriter();

        EmitThroughCapability(emitter, normal, normalCode);
        EmitThroughCapability(emitter, constructor, constructorCode, constructorCall: true);

        var normalInstructions = normalCode.ToInstructions();
        var constructorInstructions = constructorCode.ToInstructions();
        Assert.Equal(2, normalInstructions.Count(
            instruction => instruction.Opcode == WasmOpcodes.I32Store));
        Assert.Equal(2, constructorInstructions.Count(
            instruction => instruction.Opcode == WasmOpcodes.I32Store));
        Assert.Contains(normalInstructions, instruction =>
            instruction.Opcode == WasmOpcodes.I32Constant &&
            instruction.Operand == WasmInstructionOperand.Signed(0));
        Assert.DoesNotContain(normalInstructions, instruction =>
            instruction.Opcode == WasmOpcodes.LocalGet &&
            instruction.Operand == WasmInstructionOperand.Unsigned((uint)context.ObjectTemporary));
        Assert.Contains(constructorInstructions, instruction =>
            instruction.Opcode == WasmOpcodes.LocalGet &&
            instruction.Operand == WasmInstructionOperand.Unsigned((uint)context.ObjectTemporary));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void SuccessiveDisjointOwnersPublishThroughTheSamePhysicalSlot(
        WasmTarget target)
    {
        var argument = new RootSource(RootSourceKind.Argument, 0);
        var local = new RootSource(RootSourceKind.Local, 0);
        var slots = ImmutableDictionary<RootSource, int>.Empty
            .Add(argument, 0)
            .Add(local, 0);
        var emitter = CreateEmitter(
            new RecordingLayoutProvider(WasmTargetLayout.For(target)));

        var argumentMap = new MethodRootMap(
            EntryKey,
            slots,
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(
                0,
                new SafepointRootMap(0, [argument], [])));
        var argumentContext = CreateMethodEmissionContext() with
        {
            RootMap = argumentMap,
            ParameterOffset = 4,
            LocalBase = 8,
        };
        var argumentRequest = CreateInstructionRequest(
            CilOperation.Call,
            context: argumentContext);
        emitter.Emit(argumentRequest, GetCodeWriter(argumentRequest));

        var localMap = argumentMap with
        {
            Safepoints = ImmutableDictionary<int, SafepointRootMap>.Empty.Add(
                0,
                new SafepointRootMap(0, [local], [])),
        };
        var localContext = argumentContext with { RootMap = localMap };
        var localRequest = CreateInstructionRequest(CilOperation.Call, context: localContext);
        emitter.Emit(localRequest, GetCodeWriter(localRequest));

        var expectedStore = target == WasmTarget.Wasm64
            ? WasmOpcodes.I64Store
            : WasmOpcodes.I32Store;
        Assert.Single(GetCodeBytes(argumentRequest), value => value == expectedStore);
        Assert.Single(GetCodeBytes(localRequest), value => value == expectedStore);
        Assert.NotEqual(GetCodeBytes(argumentRequest), GetCodeBytes(localRequest));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void PublishesEveryRootSourceKindAtItsSlotOffset(WasmTarget target)
    {
        var argument = new RootSource(RootSourceKind.Argument, 0);
        var local = new RootSource(RootSourceKind.Local, 0);
        var spilledLocal = new RootSource(RootSourceKind.Local, 1);
        var evaluationStack = new RootSource(RootSourceKind.EvaluationStack, 0, 4);
        var directEvaluationStack = new RootSource(RootSourceKind.EvaluationStack, 1);
        var addressArgument = new RootSource(RootSourceKind.ManagedAddressArgument, 1);
        var addressLocal = new RootSource(RootSourceKind.ManagedAddressLocal, 1);
        var addressEvaluationStack = new RootSource(
            RootSourceKind.ManagedAddressEvaluationStack,
            1);
        var allocation = new RootSource(RootSourceKind.AllocationTemporary, 0);
        var sources = ImmutableArray.Create(
            argument,
            local,
            spilledLocal,
            evaluationStack,
            directEvaluationStack,
            addressArgument,
            addressLocal,
            addressEvaluationStack,
            allocation);
        var rootMap = new MethodRootMap(
            EntryKey,
            sources.Select((source, index) => (source, index)).ToImmutableDictionary(
                pair => pair.source,
                pair => pair.index),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(
                0,
                new SafepointRootMap(0, sources, [])));
        var context = CreateMethodEmissionContext() with
        {
            RootMap = rootMap,
            ValueLayout = new ValueFrameLayout(
                0,
                [],
                [],
                [],
                ImmutableHashSet<int>.Empty.Add(1)),
        };
        var filterRoots = new RecordingFilterEnvironmentRootEmitter();
        var request = CreateInstructionRequest(
            CilOperation.Call,
            context: context);
        var layout = WasmTargetLayout.For(target);
        var code = new RecordingInstructionWriter();

        CreateEmitter(new RecordingLayoutProvider(layout), filterRoots).Emit(request, code);

        var instructions = code.ToInstructions();
        var store = target == WasmTarget.Wasm32 ? WasmOpcodes.I32Store : WasmOpcodes.I64Store;
        Assert.Equal(
            Enumerable.Range(0, sources.Length).Select(slot => (uint)(slot * layout.ObjectReferenceSize)),
            instructions.Where(instruction => instruction.Opcode == store)
                .Select(instruction => instruction.Operand.Offset));
        Assert.DoesNotContain(instructions, instruction =>
            instruction.Opcode is WasmOpcodes.I32Add or WasmOpcodes.I64Add);
        Assert.Equal(1, filterRoots.Calls);
    }

    [Fact]
    public void ReturnsWithoutSafepointOrWhenRootSlotsAreAbsent()
    {
        var filterRoots = new RecordingFilterEnvironmentRootEmitter();
        var noSafepoint = CreateInstructionRequest(
            CilOperation.Call,
            context: CreateMethodEmissionContext());
        CreateEmitter(filterRoots: filterRoots).Emit(
            noSafepoint,
            GetCodeWriter(noSafepoint));

        var emptySlotsMap = new MethodRootMap(
            EntryKey,
            [],
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(
                0,
                new SafepointRootMap(0, [], [])));
        var noSlots = CreateInstructionRequest(
            CilOperation.Call,
            context: CreateMethodEmissionContext() with { RootMap = emptySlotsMap });
        CreateEmitter(filterRoots: filterRoots).Emit(
            noSlots,
            GetCodeWriter(noSlots));

        Assert.Equal(0, filterRoots.Calls);
        Assert.Empty(GetCodeBytes(noSafepoint));
        Assert.Empty(GetCodeBytes(noSlots));
    }

    [Fact]
    public void ConstructorPublicationStopsAfterFilterEnvironmentWhenNoConstructorRootsExist()
    {
        var source = new RootSource(RootSourceKind.Argument, 0);
        var rootMap = new MethodRootMap(
            EntryKey,
            ImmutableDictionary<RootSource, int>.Empty.Add(source, 0),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(
                0,
                new SafepointRootMap(0, [source], [])));
        var request = CreateInstructionRequest(
            CilOperation.NewObject,
            context: CreateMethodEmissionContext() with { RootMap = rootMap });
        var filterRoots = new RecordingFilterEnvironmentRootEmitter();

        CreateEmitter(filterRoots: filterRoots).Emit(
            request,
            GetCodeWriter(request),
            constructorCall: true);

        Assert.Equal(1, filterRoots.Calls);
        Assert.Empty(GetCodeBytes(request));
    }

    [Fact]
    public void UnknownRootSourceIsRejectedDeterministically()
    {
        var unknown = new RootSource((RootSourceKind)99, 0);
        var rootMap = new MethodRootMap(
            EntryKey,
            ImmutableDictionary<RootSource, int>.Empty.Add(unknown, 0),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(
                0,
                new SafepointRootMap(0, [unknown], [unknown])));
        var request = CreateInstructionRequest(
            CilOperation.Call,
            context: CreateMethodEmissionContext() with { RootMap = rootMap });

        var exception = Assert.Throws<InvalidOperationException>(() =>
            CreateEmitter().Emit(request, GetCodeWriter(request)));

        Assert.Contains("Unknown root source", exception.Message);
    }

    // A reference field of an argument read in place lives in the parameter that holds it; a root at an offset where the
    // argument's shape has no field is a planning error, named.
    [Fact]
    public void AnInPlaceArgumentWithNoFieldAtTheRootsOffsetIsRejected()
    {
        var pair = CliTypeIdentity.Named(new AssemblyIdentity("RootPublicationTests"), "Test", "Pair", true);
        var int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var shape = new NetWasm.Compiler.Wasm.Emission.StructResults.StructResultShape(pair,
            [new(0, 4, int32, CliValueKind.I4), new(4, 4, int32, CliValueKind.I4)], 8);
        var misplaced = new RootSource(RootSourceKind.Argument, 0, ByteOffset: 2);
        var rootMap = new MethodRootMap(
            EntryKey,
            ImmutableDictionary<RootSource, int>.Empty.Add(misplaced, 0),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new SafepointRootMap(0, [misplaced], [misplaced])));
        var request = CreateInstructionRequest(
            CilOperation.Call,
            context: CreateMethodEmissionContext() with
            {
                RootMap = rootMap,
                InPlaceFieldArguments = ImmutableDictionary<int, FieldArgument>.Empty.Add(0, new(shape, FirstParameter: 3)),
            });

        var exception = Assert.Throws<InvalidOperationException>(() => CreateEmitter().Emit(request, GetCodeWriter(request)));

        Assert.Contains("Argument 0 in place has no field at 2", exception.Message);
    }

    [Fact]
    public void InvalidPhysicalAssignmentsFailBeforeAnyPublication()
    {
        var first = new RootSource(RootSourceKind.Argument, 0);
        var second = new RootSource(RootSourceKind.Local, 0);
        var filterRoots = new RecordingFilterEnvironmentRootEmitter();
        var emitter = CreateEmitter(filterRoots: filterRoots);

        var collisionMap = new MethodRootMap(
            EntryKey,
            ImmutableDictionary<RootSource, int>.Empty
                .Add(first, 0)
                .Add(second, 0),
            ImmutableDictionary<int, SafepointRootMap>.Empty.Add(
                0,
                new SafepointRootMap(0, [first, second], [])));
        var collision = CreateInstructionRequest(
            CilOperation.Call,
            context: CreateMethodEmissionContext() with { RootMap = collisionMap });

        Assert.Throws<InvalidOperationException>(() =>
            emitter.Emit(collision, GetCodeWriter(collision)));
        Assert.Empty(GetCodeBytes(collision));
        Assert.Equal(0, filterRoots.Calls);

        var missingMap = collisionMap with
        {
            Slots = ImmutableDictionary<RootSource, int>.Empty.Add(first, 0),
            Safepoints = ImmutableDictionary<int, SafepointRootMap>.Empty.Add(
                0,
                new SafepointRootMap(0, [second], [])),
        };
        var missing = CreateInstructionRequest(
            CilOperation.Call,
            context: CreateMethodEmissionContext() with { RootMap = missingMap });

        Assert.Throws<InvalidOperationException>(() =>
            emitter.Emit(missing, GetCodeWriter(missing)));
        Assert.Empty(GetCodeBytes(missing));
        Assert.Equal(0, filterRoots.Calls);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void PromotedAggregateLanesPublishTheirLocalInsteadOfTheStaleFrame(WasmTarget target)
    {
        var argument = new RootSource(RootSourceKind.Argument, 1, 0);
        var local = new RootSource(RootSourceKind.Local, 2, 8);
        var unpromoted = new RootSource(RootSourceKind.Local, 3, 0);
        var direct = new RootSource(RootSourceKind.Local, 2);
        var stack = new RootSource(RootSourceKind.EvaluationStack, 0, 0);
        RootSource[] roots = [argument, local, unpromoted, direct, stack];
        var argumentStorage = new ManagedAggregateStorageId(ManagedAggregateStorageKind.Argument, 1);
        var localStorage = new ManagedAggregateStorageId(ManagedAggregateStorageKind.Local, 2);
        var context = CreateMethodEmissionContext() with
        {
            RootMap = new(EntryKey,
                roots.Select((source, slot) => (source, slot)).ToImmutableDictionary(pair => pair.source, pair => pair.slot),
                ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new(0, [.. roots], []))),
            ManagedAggregateValues = new(ManagedAggregateSsaPlan.Empty, ImmutableDictionary<ManagedAggregateSsaLane, int>.Empty
                .Add(new(argumentStorage, 0), 40)
                .Add(new(localStorage, 8), 41)),
        };
        var code = new RecordingInstructionWriter();

        CreateEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target)))
            .Emit(CreateInstructionRequest(CilOperation.Call, context: context), code);

        // Each slot store follows the value it publishes; the promoted lanes are read directly.
        var instructions = code.ToInstructions();
        var store = target == WasmTarget.Wasm32 ? WasmOpcodes.I32Store : WasmOpcodes.I64Store;
        var published = instructions.Select((instruction, index) => (instruction, index))
            .Where(pair => pair.instruction.Opcode == store)
            .Select(pair => instructions[pair.index - 1])
            .ToArray();
        Assert.Equal(5, published.Length);
        Assert.Equal((WasmOpcodes.LocalGet, 40u), (published[0].Opcode, published[0].Operand.UnsignedValue));
        Assert.Equal((WasmOpcodes.LocalGet, 41u), (published[1].Opcode, published[1].Operand.UnsignedValue));
        Assert.NotEqual(WasmOpcodes.LocalGet, published[2].Opcode);
    }

    // A struct a call takes by its fields from lanes, a temporary built in lanes or an argument read in place and
    // forwarded whole, has no temporary behind its stack slot, whose local holds whatever that slot last held (the -1
    // a call before pushed there, in AesCcm's EncryptCore). A root of one of its fields is published from the lane that
    // holds the field. Any other value on the stack, and one at a safepoint that is no call, is read through its slot.
    [Theory]
    [InlineData(WasmTarget.Wasm32, CilOperation.Call, false)]
    [InlineData(WasmTarget.Wasm64, CilOperation.Call, false)]
    [InlineData(WasmTarget.Wasm32, CilOperation.CallVirtual, true)]
    [InlineData(WasmTarget.Wasm64, CilOperation.CallVirtual, true)]
    [InlineData(WasmTarget.Wasm32, CilOperation.NewArray, false)]
    public void AStructACallTakesFromLanesPublishesItsLaneNotItsStackSlot(WasmTarget target, CilOperation operation,
        bool forwarded)
    {
        var (context, instance, stack) = LaneArgumentCall(forwarded);
        var code = new RecordingInstructionWriter();

        CreateEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target))).Emit(
            CreateInstructionRequest(operation, stack,
                operation == CilOperation.NewArray ? null : new CilOperand.MethodInstance(instance), context),
            code);

        var instructions = code.ToInstructions();
        var store = target == WasmTarget.Wasm32 ? WasmOpcodes.I32Store : WasmOpcodes.I64Store;
        var load = target == WasmTarget.Wasm32 ? WasmOpcodes.I32Load : WasmOpcodes.I64Load;
        var published = instructions.Select((instruction, index) => (instruction, index))
            .Where(pair => pair.instruction.Opcode == store)
            .Select(pair => instructions[pair.index - 1])
            .ToArray();
        Assert.Equal(2, published.Length);
        Assert.Equal(load, published[0].Opcode);
        if (operation == CilOperation.NewArray)
        {
            Assert.Equal(load, published[1].Opcode);
            return;
        }
        Assert.Equal((WasmOpcodes.LocalGet, forwarded ? 4u : 51u), (published[1].Opcode, published[1].Operand.UnsignedValue));
    }

    // A root at an offset where the lanes' shape has no field is a planning error, named.
    [Fact]
    public void ALaneArgumentWithNoFieldAtTheRootsOffsetIsRejected()
    {
        var (context, instance, stack) = LaneArgumentCall(forwarded: false);
        var misplaced = new RootSource(RootSourceKind.EvaluationStack, 1, ByteOffset: 2);
        context = context with
        {
            RootMap = new(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(misplaced, 0),
                ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new(0, [misplaced], []))),
        };
        var request = CreateInstructionRequest(CilOperation.Call, stack, new CilOperand.MethodInstance(instance), context);

        var exception = Assert.Throws<InvalidOperationException>(() => CreateEmitter().Emit(request, GetCodeWriter(request)));

        Assert.Contains("Argument 1 of the call at 0 is passed from lanes with no field at 2", exception.Message);
    }

    // A call at offset 0 taking two (int, int) pairs, the second from lanes: a static call passing temporary 7's lanes
    // 50 and 51, or an instance call (its receiver below the pairs) forwarding argument 2's parameters from 3; a root
    // of each pair's field at offset 4.
    private static (MethodEmissionContext Context, MethodInstanceModel Call, CliValueKind[] Stack) LaneArgumentCall(
        bool forwarded)
    {
        var pair = CliTypeIdentity.Named(new AssemblyIdentity("RootPublicationTests"), "Test", "Pair", true);
        var int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var shape = new NetWasm.Compiler.Wasm.Emission.StructResults.StructResultShape(pair,
            [new(0, 4, int32, CliValueKind.I4), new(4, 4, int32, CliValueKind.I4)], 8);
        var program = new FakeProgram();
        var signature = new MethodSignatureModel(CliValueKind.Void, [CliValueKind.ValueType, CliValueKind.ValueType]);
        var definition = program.GetMethod(EntryKey) with { IsStatic = !forwarded, Signature = signature };
        var instance = new MethodInstanceModel(definition, pair, [], signature);
        var receiver = forwarded ? 1 : 0;
        CliValueKind[] stack = forwarded
            ? [CliValueKind.ManagedReference, CliValueKind.ValueType, CliValueKind.ValueType]
            : [CliValueKind.ValueType, CliValueKind.ValueType];
        RootSource[] roots =
            [new(RootSourceKind.EvaluationStack, receiver, 4), new(RootSourceKind.EvaluationStack, receiver + 1, 4)];
        var context = CreateMethodEmissionContext() with
        {
            RootMap = new(EntryKey,
                roots.Select((source, slot) => (source, slot)).ToImmutableDictionary(entry => entry.source, entry => entry.slot),
                ImmutableDictionary<int, SafepointRootMap>.Empty.Add(0, new(0, [.. roots], []))),
        };
        context = forwarded
            ? context with
            {
                ForwardedFieldArguments = ImmutableDictionary<(int, int), int>.Empty.Add((0, 2), 2),
                InPlaceFieldArguments = ImmutableDictionary<int, FieldArgument>.Empty.Add(2, new(shape, FirstParameter: 3)),
            }
            : context with
            {
                ArgumentLanes = ArgumentLanePlan.Empty with
                {
                    Locals = ImmutableDictionary<int, NetWasm.Compiler.Wasm.Emission.StructResults.StructResultShape>.Empty
                        .Add(7, shape),
                    Arguments = ImmutableDictionary<(int, int), int>.Empty.Add((0, 1), 7),
                },
                ArgumentLaneLocals = ImmutableDictionary<int, ImmutableArray<int>>.Empty.Add(7, [50, 51]),
            };
        return (context, instance, stack);
    }

    private static IRootPublicationEmitter CreateEmitter(
        RecordingLayoutProvider? layouts = null,
        RecordingFilterEnvironmentRootEmitter? filterRoots = null)
    {
        layouts ??= new RecordingLayoutProvider();
        filterRoots ??= new RecordingFilterEnvironmentRootEmitter();
        return new[]
        {
            new RootPublicationEmitter(layouts, filterRoots, CreateValueFrameAddresses(layouts),
                new StackStorageAnchorValueEmitter(layouts, CreateValueFrameAddresses(layouts)),
                new LazyRootFrameEmitter(layouts, WasmRuntimeImports.CreateCatalog())),
        }.Cast<IRootPublicationEmitter>().Single();
    }

    private static void EmitThroughCapability(
        IRootPublicationEmitter emitter,
        InstructionEmissionRequest request,
        IWasmInstructionWriter code,
        bool constructorCall = false) =>
        emitter.Emit(request, code, constructorCall);

    private sealed class RecordingFilterEnvironmentRootEmitter :
        IFilterEnvironmentRootEmitter
    {
        public int Calls { get; private set; }

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context) => Calls++;
    }
}
