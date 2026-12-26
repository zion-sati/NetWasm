// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Emission.Values;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class MethodFrameEntryEmitterTests
{
    // An authoritative argument's slot takes its parameter at entry, a byref argument's too; an
    // authoritative local's starts empty (issue: async size, receivers no longer republished).
    [Fact]
    public void AuthoritativeArgumentSlotsTakeTheirParametersAtEntry()
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(WasmTarget.Wasm32));
        var program = new FakeProgram();
        var context = CreateMethodEmissionContext() with
        {
            ParameterOffset = 3,
            RootMap = new MethodRootMap(EntryKey, ImmutableDictionary<RootSource, int>.Empty
                .Add(new(RootSourceKind.ManagedAddressArgument, 0), 0)
                .Add(new(RootSourceKind.Argument, 1), 1)
                .Add(new(RootSourceKind.Local, 0), 2), []),
            AuthoritativeRootSlots = ImmutableDictionary<RootSource, int>.Empty
                .Add(new(RootSourceKind.ManagedAddressArgument, 0), 0)
                .Add(new(RootSourceKind.Argument, 1), 1)
                .Add(new(RootSourceKind.Local, 0), 2),
        };
        var code = new RecordingInstructionWriter();

        CreateMethodFrameEntry(program, layouts, WasmRuntimeImports.CreateCatalog()).Emit(
            code, new StructuredMethodHeader(program.GetMethod(EntryKey), null, 1, [], [], []), context);

        var instructions = code.ToInstructions();
        var stores = instructions.Select((instruction, index) => (instruction, index))
            .Where(pair => pair.instruction.Opcode == WasmOpcodes.I32Store).ToArray();
        Assert.Equal([0u, 4u, 8u], stores.Select(pair => pair.instruction.Operand.Offset));
        Assert.Equal(3u, instructions[stores[0].index - 1].Operand.UnsignedValue);
        Assert.Equal(4u, instructions[stores[1].index - 1].Operand.UnsignedValue);
        Assert.Equal(WasmOpcodes.I32Constant, instructions[stores[2].index - 1].Opcode);
    }

    // A method enters and leaves its stack trace frame; a loop twin, which runs in its method's frame, neither.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALoopTwinJoinsItsCallersStackTraceFrame(bool joins)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(WasmTarget.Wasm32));
        var program = new FakeProgram();
        var imports = WasmRuntimeImports.CreateCatalog();
        var context = CreateMethodEmissionContext() with
        {
            StackTraceMethod = new(default, null, Numbers.TracedMethod(17)),
            JoinsCallerStackTraceFrame = joins,
            RuntimeImportSelection = CreateMethodEmissionContext().RuntimeImportSelection with { IncludeStackTrace = true },
        };
        var entry = new RecordingInstructionWriter();
        var exit = new RecordingInstructionWriter();

        CreateMethodFrameEntry(program, layouts, imports).Emit(
            entry, new StructuredMethodHeader(program.GetMethod(EntryKey), null, 1, [], [], []), context);
        CreateMethodFrameExit(imports).Emit(exit, context);

        bool Calls(RecordingInstructionWriter code, RuntimeImportSymbol symbol) => code.ToInstructions().Any(instruction =>
            instruction.Opcode == WasmOpcodes.Call &&
            instruction.Operand.UnsignedValue == (uint)imports.Resolve(symbol, context.RuntimeImportSelection));
        Assert.Equal(!joins, Calls(entry, RuntimeImportSymbol.StackTraceFrameEnter));
        Assert.Equal(!joins, Calls(exit, RuntimeImportSymbol.StackTraceFrameLeave));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    // A promoted argument's lanes take its value with no copy; then its local addresses its frame backing, the
    // place a store of the whole argument writes and the lanes reload from, not the caller's copy.
    public void SelectedAggregateArgumentInitializesLanesThenAddressesItsFrameBackingWithoutACopy(
        WasmTarget target)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var imports = WasmRuntimeImports.CreateCatalog();
        var addresses = new RecordingValueFrameAddressEmitter();
        var copies = new RecordingValueCopies();
        var value = CliTypeIdentity.Named(Assembly, "Test", "SelectedArgument", true);
        var storage = new ManagedAggregateStorageId(
            ManagedAggregateStorageKind.Argument,
            0);
        var low = new ManagedAggregateSsaLane(storage, 0);
        var high = new ManagedAggregateSsaLane(storage, sizeof(int));
        var plan = new ManagedAggregateSsaPlan(
            ImmutableDictionary<ManagedAggregateStorageId, ManagedAggregateStorage>
                .Empty.Add(storage, new(storage, value, 2 * sizeof(int), true)),
            [low, high],
            ImmutableDictionary<ManagedAggregateSsaLane, ManagedAggregateSsaValue>
                .Empty.Add(low, new(0)).Add(high, new(1)),
            [], [], [], [], [], []);
        var context = CreateMethodEmissionContext() with
        {
            ParameterOffset = 1,
            ValueLayout = new(
                2 * sizeof(int),
                [],
                ImmutableDictionary<int, int>.Empty.Add(0, 0),
                [],
                []),
            ManagedAggregateValues = new(
                plan,
                ImmutableDictionary<ManagedAggregateSsaLane, int>.Empty
                    .Add(low, 30)
                    .Add(high, 31)),
        };
        var emitter = new MethodFrameEntryEmitter(
            layouts,
            new FixedArgumentValueLayout(new(value, 2 * sizeof(int), sizeof(int), [])),
            imports,
            new StackTraceFrameEntryEmitter(imports),
            addresses,
            new ValueFrameEntryEmitter(layouts,
                new FixedArgumentValueLayout(new(value, 2 * sizeof(int), sizeof(int), [])),
                new RecordingArgumentSignatureTypeResolver(value), imports,
                new RuntimeValueFrameAllocator(new AddressInstructionEmitter(layouts), imports), addresses,
                new ValueFrameInitializationEmitter(layouts, layouts, addresses), copies,
                new ManagedAggregateValueInitializer(layouts)),
            new RecordingFilterEnvironmentRootEmitter(),
            new ManagedByRefAggregateInitializationEmitter(layouts), new LandingPadRestoreEmitter(layouts, imports));
        var code = new RecordingInstructionWriter();

        emitter.Emit(
            code,
            new StructuredMethodHeader(
                new FakeProgram().GetMethod(EntryKey), null, 1, [], [], []),
            context);

        Assert.Empty(copies.Requests);
        var sets = code.ToInstructions()
            .Where(instruction => instruction.Opcode == WasmOpcodes.LocalSet)
            .Select(instruction => instruction.Operand.UnsignedValue);
        Assert.Equal([30u, 31u, 1u], sets.Where(local => local is 1 or 30 or 31));
        Assert.Equal([0], addresses.Offsets);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, 12, 4)]
    [InlineData(WasmTarget.Wasm32, 16, 8)]
    [InlineData(WasmTarget.Wasm64, 16, 8)]
    [InlineData(WasmTarget.Wasm64, 24, 8)]
    public void CopiesMutableValueArgumentsAndRebindsEachPointerBeforeFilterCapture(
        WasmTarget target, int size, int alignment)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var imports = WasmRuntimeImports.CreateCatalog();
        var addresses = new RecordingValueFrameAddressEmitter();
        var copies = new RecordingValueCopies();
        var value = CliTypeIdentity.Named(Assembly, "Test", "OwnedArgument", true);
        var values = new FixedArgumentValueLayout(new(value, size, alignment, [0]));
        var capture = new FilterCapture(new(true, 0), value, 2 * size + 8, []);
        var context = CreateMethodEmissionContext() with
        {
            ParameterOffset = 1,
            ValueLayout = new ValueFrameLayout(3 * size + 8, [],
                ImmutableDictionary<int, int>.Empty.Add(0, 0).Add(1, size), [], []),
            FilterEnvironment = new FilterEnvironmentLayout(3 * size + 8, 0, 2 * size,
                ImmutableDictionary<CapturedSlot, FilterCapture>.Empty.Add(capture.Slot, capture))
            {
                ParentRootFrameOffset = 2 * size + 4,
            },
        };
        var emitter = new[] { new MethodFrameEntryEmitter(layouts, values, imports,
            new StackTraceFrameEntryEmitter(imports), addresses,
            new ValueFrameEntryEmitter(layouts, values, new RecordingArgumentSignatureTypeResolver(value),
                imports, new RuntimeValueFrameAllocator(new AddressInstructionEmitter(layouts), imports), addresses,
                new ValueFrameInitializationEmitter(layouts, values, addresses), copies,
                new ManagedAggregateValueInitializer(layouts)),
            new RecordingFilterEnvironmentRootEmitter(),
            new ManagedByRefAggregateInitializationEmitter(layouts), new LandingPadRestoreEmitter(layouts, imports)) }
            .Cast<IMethodFrameEntryEmitter>().Single();
        var code = new RecordingInstructionWriter();

        emitter.Emit(code, new StructuredMethodHeader(new FakeProgram().GetMethod(EntryKey),
            null, 1, [], [], []), context);

        Assert.Equal(2, copies.Requests.Count);
        Assert.All(copies.Requests, request =>
        {
            Assert.Equal(context.ObjectTemporary, request.Destination);
            Assert.Equal(size, request.Size);
            Assert.Equal(alignment, request.Alignment);
        });
        Assert.Equal([1, 2], copies.Requests.Select(request => request.Source).Order());
        var instructions = code.ToInstructions();
        var rebinding = instructions.Select((instruction, index) => (instruction, index))
            .Where(item => item.instruction.Opcode == WasmOpcodes.LocalSet &&
                item.instruction.Operand.UnsignedValue is 1 or 2).ToArray();
        Assert.Equal(2, rebinding.Length);
        Assert.All(rebinding, item => Assert.Equal(
            WasmInstruction.WithOperand(WasmOpcodes.LocalGet,
                WasmInstructionOperand.Unsigned((uint)context.ObjectTemporary)),
            instructions[item.index - 1]));
        var captureCopy = Array.FindIndex(instructions.ToArray(), instruction =>
            instruction.Opcode == WasmOpcodes.Prefixed &&
            instruction.Operand == WasmInstructionOperand.PrefixedTriple(WasmOpcodes.MemoryCopy, 0, 0));
        Assert.True(captureCopy > rebinding.Max(item => item.index));
        Assert.Equal([0, size, 2 * size, 2 * size + 4, capture.Offset], addresses.Offsets.Order().ToArray());
    }

    // A struct argument passed by its fields is stored into its frame copy field by field, then its padding as zeros:
    // the frame's memory holds what an earlier call's frame left there (MemoryPack's int? showed an address), and a
    // whole copy of the argument would have carried the zeros its padding had.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AnArgumentPassedByItsFieldsStoresItsPaddingAsZeros(WasmTarget target)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var imports = WasmRuntimeImports.CreateCatalog();
        var addresses = new RecordingValueFrameAddressEmitter();
        var nullable = CliTypeIdentity.Named(Assembly, "Test", "NullableInt", true);
        var values = new FixedArgumentValueLayout(new(nullable, 8, 4, []));
        var boolean = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
        var int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var shape = new NetWasm.Compiler.Wasm.Emission.StructResults.StructResultShape(nullable,
            [new(0, 1, boolean, CliValueKind.I4), new(4, 4, int32, CliValueKind.I4)], 8);
        var context = CreateMethodEmissionContext() with
        {
            ParameterOffset = 1,
            ValueLayout = new ValueFrameLayout(8, [], ImmutableDictionary<int, int>.Empty.Add(0, 0), [], []),
            FieldArguments = ImmutableDictionary<int, FieldArgument>.Empty.Add(0, new(shape, FirstParameter: 5)),
        };
        var emitter = new ValueFrameEntryEmitter(layouts, values, new RecordingArgumentSignatureTypeResolver(nullable),
            imports, new RuntimeValueFrameAllocator(new AddressInstructionEmitter(layouts), imports), addresses,
            new ValueFrameInitializationEmitter(layouts, values, addresses), new RecordingValueCopies(),
            new ManagedAggregateValueInitializer(layouts));
        var code = new RecordingInstructionWriter();

        emitter.Emit(code, new StructuredMethodHeader(new FakeProgram().GetMethod(EntryKey), null, 1, [], [], []),
            context);

        var stores = code.ToInstructions()
            .Where(static instruction => instruction.Opcode is WasmOpcodes.I32Store8 or WasmOpcodes.I32Store16 or
                WasmOpcodes.I32Store)
            .Select(static instruction => (instruction.Opcode, instruction.Operand.Offset))
            .ToArray();
        Assert.Equal(
        [
            (WasmOpcodes.I32Store8, 0u), (WasmOpcodes.I32Store, 4u),
            (WasmOpcodes.I32Store16, 1u), (WasmOpcodes.I32Store8, 3u),
        ], stores);
    }

    private sealed class FixedArgumentValueLayout(ValueLayout layout) : IValueLayoutProvider
    {
        public ValueLayout GetValueLayout(CliTypeIdentity type)
        {
            Assert.Equal(layout.Type, type);
            return layout;
        }
    }

    private sealed class RecordingValueCopies : IValueCopyEmitter
    {
        public List<(int Destination, int Size, int Alignment, int WidestChunk, int Source)> Requests { get; } = [];

        public void Emit(IWasmInstructionWriter code, int destinationLocal, int size,
            int alignment, int widestChunk, Action<IWasmInstructionWriter> emitSource,
            MethodEmissionContext? inlineContext = null)
        {
            var source = new RecordingInstructionWriter();
            emitSource(source);
            var instruction = Assert.Single(source.ToInstructions());
            Assert.Equal(WasmOpcodes.LocalGet, instruction.Opcode);
            Requests.Add((destinationLocal, size, alignment, widestChunk, (int)instruction.Operand.UnsignedValue));
        }
    }

    // A zeroed frame is cleared once after it is entered, with stores from the frame's
    // address up to 256 bytes and one fill above, the stores leaving an authoritative argument's slot to its copy; the
    // entry then writes only authoritative arguments, since an authoritative local's slot already holds null.
    [Theory]
    [InlineData(WasmTarget.Wasm32, 4)]
    [InlineData(WasmTarget.Wasm64, 3)]
    [InlineData(WasmTarget.Wasm32, 100)]
    public void AZeroedFrameIsClearedOnceAfterEntry(WasmTarget target, int slots)
    {
        var program = new FakeProgram();
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var argument = new RootSource(RootSourceKind.Argument, 0);
        var local = new RootSource(RootSourceKind.Local, 0);
        var slotMap = Enumerable.Range(2, slots - 2).ToImmutableDictionary(index => new RootSource(RootSourceKind.Local, index), index => index)
            .Add(argument, 0).Add(local, 1);
        var context = CreateMethodEmissionContext() with
        {
            RootMap = new MethodRootMap(EntryKey, slotMap, []),
            AuthoritativeRootSlots = ImmutableDictionary<RootSource, int>.Empty.Add(argument, 0).Add(local, 1),
            RootFrameStartsZeroed = true,
        };
        var code = new RecordingInstructionWriter();

        CreateMethodFrameEntry(program, layouts, WasmRuntimeImports.CreateCatalog()).Emit(
            code, new StructuredMethodHeader(program.GetMethod(EntryKey), null, 1, [], [], []), context);

        var instructions = code.ToInstructions();
        var size = slots * WasmTargetLayout.For(target).ObjectReferenceSize;
        var expected = new RecordingInstructionWriter();
        FrameSlotZeroing.Emit(expected, WasmTargetLayout.For(target), writer => writer.Write(
            WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)context.RootFrame))), slots,
            new HashSet<int> { 0 });
        var zeroing = expected.ToInstructions();
        var entered = instructions.IndexOf(instructions.First(instruction => instruction.Opcode == WasmOpcodes.LocalSet &&
            instruction.Operand.UnsignedValue == (uint)context.RootFrame));
        Assert.True(entered >= 0);
        // A v128 constant's operand holds its bytes by reference, so instructions compare by their text.
        Assert.Equal(zeroing.Select(instruction => instruction.ToString()),
            instructions.Skip(entered + 1).Take(zeroing.Length).Select(instruction => instruction.ToString()));
        Assert.Contains(zeroing, instruction => instruction.Opcode is WasmOpcodes.SimdPrefixed or WasmOpcodes.Prefixed);
        Assert.Equal(size > FrameRangeZeroing.MaximumStoredBytes, zeroing.Any(instruction =>
            instruction.Operand == WasmInstructionOperand.PrefixedPair(WasmOpcodes.MemoryFill, 0)));
        // After the zeroing: the argument's store, and nothing for the local.
        var rest = instructions.Skip(entered + 1 + zeroing.Length).ToArray();
        Assert.Single(rest, instruction => instruction.Opcode is WasmOpcodes.I32Store or WasmOpcodes.I64Store);
        Assert.DoesNotContain(rest, instruction => instruction.Opcode == WasmOpcodes.Prefixed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExceptionBlocksAddNoSlotToTheMethodFrame(bool includeFilterAndTrace)
    {
        var program = new FakeProgram();
        var layouts = new RecordingLayoutProvider();
        var imports = WasmRuntimeImports.CreateCatalog();
        var context = CreateMethodEmissionContext() with
        {
            ExceptionCellFrames = ImmutableDictionary<StructuredExceptionGroupId, int>.Empty.Add(new(0), 40),
            ValueLayout = new ValueFrameLayout(includeFilterAndTrace ? 16 : 0, [], [], [], []),
            FilterEnvironment = includeFilterAndTrace
                ? new FilterEnvironmentLayout(16, 1, 0, [])
                : FilterEnvironmentLayout.Empty,
            StackTraceMethod = new(default, null, Numbers.TracedMethod(includeFilterAndTrace ? 1 : 0)),
            RuntimeImportSelection = new(WasmModuleProfile.CoreApplication,
                IncludeTerminalExceptionReporter: true, IncludeStackTrace: true),
        };
        var code = new RecordingInstructionWriter();
        CreateMethodFrameEntry(program, layouts, imports).Emit(code,
            new StructuredMethodHeader(program.GetMethod(EntryKey), null, 1, [], [], []), context);
        CreateMethodFrameExit(imports).Emit(code, context);
        var instructions = code.ToInstructions();
        // A block's exception lives in a frame its landing pad enters, so the method enters none of its own; only a
        // filter environment's frame remains.
        Assert.Equal(0, context.RootSlotCount);
        Assert.Equal(includeFilterAndTrace ? 1 : 0, instructions.Count(instruction =>
            instruction.Opcode == WasmOpcodes.Call &&
            instruction.Operand.UnsignedValue == (uint)imports.Resolve(RuntimeImportSymbol.RootFrameEnter)));
        Assert.Equal(includeFilterAndTrace ? 1 : 0, instructions.Count(instruction =>
            instruction.Opcode == WasmOpcodes.Call &&
            instruction.Operand.UnsignedValue == (uint)imports.Resolve(RuntimeImportSymbol.RootFrameLeave)));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32, 0)]
    [InlineData(WasmTarget.Wasm32, 1)]
    [InlineData(WasmTarget.Wasm64, 1)]
    public void InitializesValueTypeFilterCaptureForEachTargetWidth(
        WasmTarget target,
        int rootSlots)
    {
        var program = new FakeProgram();
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var valueType = CliTypeIdentity.Named(
            Assembly,
            "Test",
            "Value",
            isValueType: true,
            CliValueKind.ValueType);
        var capture = new FilterCapture(
            new CapturedSlot(true, 0),
            valueType,
            8,
            []);
        var context = CreateMethodEmissionContext() with
        {
            ValueLayout = new ValueFrameLayout(24, [], [], [], []),
            FilterEnvironment = new FilterEnvironmentLayout(
                24,
                rootSlots,
                0,
                ImmutableDictionary<CapturedSlot, FilterCapture>.Empty.Add(
                    capture.Slot,
                    capture))
            {
                ParentRootFrameOffset = 4,
            },
        };
        var body = new CilMethodBody(
            program.GetMethod(EntryKey),
            1,
            [],
            []);
        var code = new RecordingInstructionWriter();

        CreateMethodFrameEntry(
            program,
            layouts,
            WasmRuntimeImports.CreateCatalog()).Emit(code, Header(body), context);

        var bytes = code.ToArray();
        Assert.Contains(WasmOpcodes.Prefixed, bytes);
        Assert.Contains(
            target == WasmTarget.Wasm64
                ? WasmOpcodes.I64Constant
                : WasmOpcodes.I32Constant,
            bytes);
    }

    [Fact]
    public void InitializesRootFrameValueFrameAndValueArgumentStorage()
    {
        var program = new FakeProgram();
        var layouts = new RecordingLayoutProvider();
        var imports = WasmRuntimeImports.CreateCatalog();
        var addresses = new RecordingValueFrameAddressEmitter();
        var filterRoots = new RecordingFilterEnvironmentRootEmitter();
        var argumentTypes = new RecordingArgumentSignatureTypeResolver(
            CliTypeIdentity.FromStackKind(CliValueKind.I4));
        var context = CreateMethodEmissionContext() with
        {
            RootMap = new MethodRootMap(
                EntryKey,
                ImmutableDictionary<RootSource, int>.Empty.Add(
                    new RootSource(RootSourceKind.Argument, 0),
                    0),
                []),
            ValueLayout = new ValueFrameLayout(
                24,
                ImmutableDictionary<int, int>.Empty.Add(0, 4),
                ImmutableDictionary<int, int>.Empty.Add(0, 8),
                [],
                []),
        };
        var emitter = CreateEmitter(
            layouts,
            imports,
            argumentTypes,
            addresses,
            filterRoots);
        var code = new RecordingInstructionWriter();

        emitter.Emit(
            code,
            // A C# method's header, which carries localsinit.
            new StructuredMethodHeader(
                program.GetMethod(EntryKey),
                null,
                1,
                [CliValueKind.I4],
                [CliTypeIdentity.FromStackKind(CliValueKind.I4)],
                [])
            {
                InitializesLocals = true,
            },
            context);

        var instructions = code.ToInstructions();
        Assert.Equal(
            context.RootSlotCount,
            instructions.First(instruction =>
                instruction.Opcode == WasmOpcodes.I32Constant).Operand.SignedValue);
        Assert.Contains(
            instructions,
            instruction => instruction.Opcode == WasmOpcodes.Call &&
                instruction.Operand.UnsignedValue ==
                (uint)imports.Resolve(RuntimeImportSymbol.RootFrameEnter));
        Assert.Contains(
            instructions,
            instruction => instruction.Opcode == WasmOpcodes.LocalSet &&
                instruction.Operand.UnsignedValue == (uint)context.RootFrame);
        Assert.DoesNotContain(
            instructions,
            instruction => instruction.Opcode == WasmOpcodes.LocalTee &&
                instruction.Operand.UnsignedValue == (uint)context.RootFrame);
        Assert.Contains(
            instructions,
            instruction => instruction.Opcode == WasmOpcodes.Call &&
                instruction.Operand.UnsignedValue ==
                (uint)imports.Resolve(RuntimeImportSymbol.ValueFrameEnter));
        Assert.Equal([4, 4, 8], addresses.Offsets);
        Assert.Equal(0, filterRoots.Calls);
        Assert.Contains(WasmOpcodes.I32Store, code.ToArray());
        Assert.DoesNotContain(
            code.ToInstructions(),
            instruction => instruction.Opcode == WasmOpcodes.Prefixed &&
                instruction.Operand == WasmInstructionOperand.PrefixedPair(
                    WasmOpcodes.MemoryFill,
                    0));
    }

    [Fact]
    public void BindsPromotedScalarFrameOffsetToItsShadowLocal()
    {
        var program = new FakeProgram();
        var layouts = new RecordingLayoutProvider();
        var imports = WasmRuntimeImports.CreateCatalog();
        var addresses = new RecordingValueFrameAddressEmitter();
        var type = CliTypeIdentity.FromStackKind(CliValueKind.I4);
        var plan = new AddressTakenScalarPromotionPlan(
            ImmutableDictionary<int, CliTypeIdentity>.Empty.Add(0, type),
            []);
        var context = CreateMethodEmissionContext() with
        {
            LocalBase = 7,
            ValueLayout = new ValueFrameLayout(
                8,
                ImmutableDictionary<int, int>.Empty.Add(0, 4),
                [],
                [],
                [])
            {
                AddressTakenScalarPromotions = plan,
            },
            AddressTakenScalarPromotions = new(
                plan,
                ImmutableDictionary<int, int>.Empty.Add(0, 41)),
        };
        var code = new RecordingInstructionWriter();

        CreateEmitter(
            layouts,
            imports,
            new RecordingArgumentSignatureTypeResolver(type),
            addresses,
            new RecordingFilterEnvironmentRootEmitter()).Emit(
                code,
                new StructuredMethodHeader(
                    program.GetMethod(EntryKey),
                    null,
                    1,
                    [CliValueKind.I4],
                    [type],
                    []),
                context);

        Assert.Contains(
            code.ToInstructions(),
            instruction => instruction.Opcode == WasmOpcodes.LocalSet &&
                instruction.Operand.UnsignedValue == 41u);
        Assert.DoesNotContain(
            code.ToInstructions(),
            instruction => instruction.Opcode == WasmOpcodes.LocalSet &&
                instruction.Operand.UnsignedValue == 7u);
        Assert.Contains(4, addresses.Offsets);
    }

    [Fact]
    public void StoresScalarFilterArgumentCaptureAndPublishesFilterRoot()
    {
        var layouts = new RecordingLayoutProvider();
        var imports = WasmRuntimeImports.CreateCatalog();
        var addresses = new RecordingValueFrameAddressEmitter();
        var filterRoots = new RecordingFilterEnvironmentRootEmitter();
        var capture = new FilterCapture(
            new CapturedSlot(true, 1),
            CliTypeIdentity.FromStackKind(CliValueKind.I4),
            12,
            []);
        var context = CreateMethodEmissionContext() with
        {
            FilterEnvironment = new FilterEnvironmentLayout(
                24,
                0,
                0,
                ImmutableDictionary<CapturedSlot, FilterCapture>.Empty.Add(
                    capture.Slot,
                    capture))
            {
                ParentRootFrameOffset = 4,
            },
        };
        var emitter = CreateEmitter(
            layouts,
            imports,
            new RecordingArgumentSignatureTypeResolver(
                CliTypeIdentity.FromStackKind(CliValueKind.I4)),
            addresses,
            filterRoots);

        var code = new RecordingInstructionWriter();
        emitter.Emit(
            code,
            new StructuredMethodHeader(
                new FakeProgram().GetMethod(EntryKey), null, 1, [], [], []),
            context);

        Assert.Equal([0, 4, 12], addresses.Offsets);
        Assert.Equal(1, filterRoots.Calls);
        Assert.Contains(WasmOpcodes.I32Store, code.ToArray());
        Assert.DoesNotContain(WasmOpcodes.Prefixed, code.ToArray());
    }

    private static IMethodFrameEntryEmitter CreateEmitter(
        RecordingLayoutProvider layouts,
        IRuntimeImportResolver imports,
        IArgumentSignatureTypeResolver argumentTypes,
        IValueFrameAddressEmitter addresses,
        IFilterEnvironmentRootEmitter filterRoots) =>
        new[]
        {
            new MethodFrameEntryEmitter(
                layouts,
                layouts,
                imports,
                new StackTraceFrameEntryEmitter(imports),
                addresses,
                new ValueFrameEntryEmitter(layouts, layouts, argumentTypes, imports,
                    new RuntimeValueFrameAllocator(new AddressInstructionEmitter(layouts), imports), addresses,
                    new ValueFrameInitializationEmitter(layouts, layouts, addresses),
                    new SmallValueCopyEmitter(new BulkValueCopyEmitter(layouts)),
                    new ManagedAggregateValueInitializer(layouts)),
                filterRoots,
                new ManagedByRefAggregateInitializationEmitter(layouts), new LandingPadRestoreEmitter(layouts, imports)),
        }.Cast<IMethodFrameEntryEmitter>().Single();

    private sealed class RecordingValueFrameAddressEmitter : IValueFrameAddressEmitter
    {
        public List<int> Offsets { get; } = [];

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, int offset) =>
            Offsets.Add(offset);

        public void Emit(
            IWasmInstructionWriter code,
            MethodEmissionContext context,
            FilterCapture capture) => Offsets.Add(capture.Offset);
    }

    private sealed class RecordingFilterEnvironmentRootEmitter :
        IFilterEnvironmentRootEmitter
    {
        public int Calls { get; private set; }

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context) => Calls++;
    }

    private sealed class RecordingArgumentSignatureTypeResolver(CliTypeIdentity type) :
        IArgumentSignatureTypeResolver
    {
        public CliTypeIdentity Resolve(StructuredMethodHeader header, int index) => type;
    }
}
