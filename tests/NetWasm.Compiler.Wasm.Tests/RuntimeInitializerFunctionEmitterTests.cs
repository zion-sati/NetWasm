// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class RuntimeInitializerFunctionEmitterTests
{
    [Fact]
    public void InitializationUsesTargetWidthAndNamedRuntimeImports()
    {
        var runtimeImports = WasmRuntimeImports.CreateCatalog();
        var wasm32 = Emit(WasmTargetLayout.Wasm32, runtimeImports);
        var wasm64 = Emit(WasmTargetLayout.Wasm64, runtimeImports);

        Assert.Equal([0, WasmOpcodes.I32Constant], wasm32[..2]);
        Assert.Equal([0, WasmOpcodes.I64Constant], wasm64[..2]);
        Assert.Equal(WasmOpcodes.End, wasm32[^1]);
        Assert.Contains(
            Call(runtimeImports.Resolve(RuntimeImportSymbol.Initialize)),
            Calls(wasm32));
        Assert.Contains(
            Call(runtimeImports.Resolve(RuntimeImportSymbol.RegisterTypes)),
            Calls(wasm32));
        Assert.Contains(
            Call(runtimeImports.Resolve(RuntimeImportSymbol.RegisterStaticRoots)),
            Calls(wasm32));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InitializesFinalizationOnlyWhenSelected(bool includeFinalization)
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        var code = new GeneratedFunctionWriterFactory().Create();
        var lease = new GeneratedFunctionWriterLease(
            code.Bytes,
            code.Snapshots,
            writer);
        var selection = new RuntimeImportSelection(
            WasmModuleProfile.CoreApplication,
            IncludeTerminalExceptionReporter: true,
            IncludeFinalization: includeFinalization);

        new InitializerHarness(
            new FixedStaticDataLayout(0),
            imports,
            new RecordingAddressEmitter(),
            new RecordingRuntimeCoreInitializer()).Initialize(
                lease,
                TestRuntimeInitialization.Create(512, selection));

        Assert.Equal(
            includeFinalization,
            writer.ToInstructions().Any(instruction =>
                instruction.Opcode == WasmOpcodes.Call &&
                instruction.Operand.UnsignedValue == (uint)imports.Resolve(
                    RuntimeImportSymbol.InitializeFinalization,
                    selection with { IncludeFinalization = true })));
    }

    // The static Type objects become their types' objects once those types are registered.
    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void RegistersTheStaticTypeObjectsWhenThereAreAny(int count)
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        var code = new GeneratedFunctionWriterFactory().Create();
        var lease = new GeneratedFunctionWriterLease(code.Bytes, code.Snapshots, writer);
        var selection = new RuntimeImportSelection(
            WasmModuleProfile.CoreApplication,
            IncludeTerminalExceptionReporter: true);

        new InitializerHarness(
            new FixedStaticDataLayout(0) { TypeObjectRuns = count == 0 ? [] : [new(640, count, 8)] },
            imports,
            new RecordingAddressEmitter(),
            new RecordingRuntimeCoreInitializer()).Initialize(
                lease,
                TestRuntimeInitialization.Create(512, selection));

        var instructions = writer.ToInstructions().ToArray();
        var register = WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(
            (uint)imports.Resolve(RuntimeImportSymbol.RegisterTypeObjects, selection)));
        var call = Array.IndexOf(instructions, register);
        if (count == 0)
        {
            Assert.Equal(-1, call);
            return;
        }
        Assert.Equal(
            [
                WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(count)),
                WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(8)),
            ],
            instructions[(call - 2)..call]);
    }

    // Objects an edit of a running program added lie apart from the first ones.
    [Fact]
    public void RegistersEachRunOfStaticTypeObjects()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        var addresses = new RecordingAddressEmitter();
        var code = new GeneratedFunctionWriterFactory().Create();
        var selection = new RuntimeImportSelection(
            WasmModuleProfile.CoreApplication,
            IncludeTerminalExceptionReporter: true);

        new InitializerHarness(
            new FixedStaticDataLayout(0) { TypeObjectRuns = [new(640, 3, 8), new(4096, 1, 8)] },
            imports,
            addresses,
            new RecordingRuntimeCoreInitializer()).Initialize(
                new GeneratedFunctionWriterLease(code.Bytes, code.Snapshots, writer),
                TestRuntimeInitialization.Create(512, selection));

        var register = WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(
            (uint)imports.Resolve(RuntimeImportSymbol.RegisterTypeObjects, selection)));
        Assert.Equal(2, writer.ToInstructions().Count(instruction => instruction == register));
        Assert.Contains(640, addresses.Constants);
        Assert.Contains(4096, addresses.Constants);
    }

    // A program that takes edits calls the function that registers what they add, once it has registered its own.
    [Fact]
    public void WhatEditsAddIsRegisteredAfterTheProgramsOwn()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        var code = new GeneratedFunctionWriterFactory().Create();
        var plan = TestRuntimeInitialization.Create(512, new RuntimeImportSelection(WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: true));

        new InitializerHarness(new FixedStaticDataLayout(0) { TypeObjectRuns = [new(640, 3, 8)] }, imports, new RecordingAddressEmitter(), new RecordingRuntimeCoreInitializer())
            .Initialize(new GeneratedFunctionWriterLease(code.Bytes, code.Snapshots, writer), plan with { AddedTypeObjectsFunctionIndex = 4321 });

        var calls = writer.ToInstructions().Where(static instruction => instruction.Opcode == WasmOpcodes.Call).ToList();
        var own = calls.IndexOf(Call(imports.Resolve(RuntimeImportSymbol.RegisterTypeObjects, plan.RuntimeImportSelection)));
        Assert.True(own >= 0);
        Assert.Equal(Call(4321), calls[own + 1]);

        static WasmInstruction Call(int function) => WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)function));
    }

    // The shared arrays' cast table: its address, then its entry count.
    [Theory]
    [InlineData(0)]
    [InlineData(720)]
    public void RegistersTheSharedArrayTargetsWhenThereIsATable(int table)
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        var addresses = new RecordingAddressEmitter();
        var code = new GeneratedFunctionWriterFactory().Create();
        var selection = new RuntimeImportSelection(
            WasmModuleProfile.CoreApplication,
            IncludeTerminalExceptionReporter: true,
            IncludeSharedArrays: true);

        new InitializerHarness(
            new FixedStaticDataLayout(0) { SharedArrayTargetsAddress = table, SharedArrayTargetCount = 5 },
            imports,
            addresses,
            new RecordingRuntimeCoreInitializer()).Initialize(
                new GeneratedFunctionWriterLease(code.Bytes, code.Snapshots, writer),
                TestRuntimeInitialization.Create(512, selection));

        var instructions = writer.ToInstructions().ToArray();
        var register = Array.IndexOf(instructions, WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned(
                (uint)imports.Resolve(RuntimeImportSymbol.RegisterSharedArrays, selection))));
        Assert.Equal(table != 0, register >= 0);
        Assert.Equal(table != 0, addresses.Constants.Contains(720));
        if (table != 0)
        {
            Assert.Equal(
                WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(5)),
                instructions[register - 1]);
        }
    }

    // The word GetType reads holds the address of the runtime's cache, so it is as wide as an address.
    [Theory]
    [InlineData(WasmTarget.Wasm32, 0, 0)]
    [InlineData(WasmTarget.Wasm32, 740, WasmOpcodes.I32Store)]
    [InlineData(WasmTarget.Wasm64, 740, WasmOpcodes.I64Store)]
    public void StoresTheTypeObjectCacheInItsWordWhenThereIsOne(WasmTarget target, int word, byte store)
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        var addresses = new RecordingAddressEmitter();
        var code = new GeneratedFunctionWriterFactory().Create();
        var plan = TestRuntimeInitialization.Create(512);

        new InitializerHarness(
            new FixedStaticDataLayout(0) { TypeObjectCacheAddress = new(ProgramNumberKind.TypeObjectCache, word) },
            imports,
            addresses,
            new RecordingRuntimeCoreInitializer(),
            WasmTargetLayout.For(target)).Initialize(
                new GeneratedFunctionWriterLease(code.Bytes, code.Snapshots, writer),
                plan);

        var instructions = writer.ToInstructions().ToArray();
        var cache = Array.IndexOf(instructions, WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned(
                (uint)imports.Resolve(RuntimeImportSymbol.TypeObjectCache, plan.RuntimeImportSelection))));
        Assert.Equal(word != 0, cache >= 0);
        Assert.Equal(word != 0, addresses.Constants.Contains(740));
        if (word != 0)
        {
            Assert.Equal(store, instructions[cache + 1].Opcode);
        }
    }

    [Fact]
    public void RegistersEveryTypeAndEveryStaticRootThroughOneTableCallEach()
    {
        var staticData = new FixedStaticDataLayout(200) { TypeTableAddress = new(ProgramNumberKind.TypeTable, 300) };
        var imports = new RecordingRuntimeImportResolver();
        var addresses = new RecordingAddressEmitter();
        var core = new RecordingRuntimeCoreInitializer();
        var initializer = new InitializerHarness(staticData, imports, addresses, core);
        var code = new GeneratedFunctionWriterFactory().Create();

        initializer.Initialize(code, TestRuntimeInitialization.Create(512));

        Assert.Equal(512, core.StaticDataEnd);
        Assert.Single(imports.Symbols, symbol => symbol == RuntimeImportSymbol.RegisterTypes);
        Assert.Single(imports.Symbols, symbol => symbol == RuntimeImportSymbol.RegisterStaticRoots);
        Assert.Contains(300, addresses.Constants);
        Assert.Contains(200, addresses.Constants);
    }

    [Fact]
    public void AProgramWithoutStaticRootsRegistersNone()
    {
        var imports = new RecordingRuntimeImportResolver();

        new InitializerHarness(
            new FixedStaticDataLayout(0),
            imports,
            new RecordingAddressEmitter(),
            new RecordingRuntimeCoreInitializer()).Initialize(
                new GeneratedFunctionWriterFactory().Create(),
                TestRuntimeInitialization.Create(512));

        Assert.DoesNotContain(RuntimeImportSymbol.RegisterStaticRoots, imports.Symbols);
    }

    [Fact]
    public void EnabledStackTracePlanInitializesExceptionTraceLayout()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var plan = new StackTraceMethodPlan(
            ImmutableDictionary<EntityKey, int>.Empty,
            ImmutableDictionary<string, int>.Empty,
            [new(1, "Example.Program.Main()")],
            ImmutableDictionary<int, ImmutableArray<StackTraceLocationSymbol>>.Empty,
            29,
            31);

        var code = new GeneratedFunctionWriterFactory().Create();
        var instructionWriter = new EmitterTestSupport.RecordingInstructionWriter();
        var addresses = new RecordingAddressEmitter();
        var recordingCode = new GeneratedFunctionWriterLease(
            code.Bytes,
            code.Snapshots,
            instructionWriter);
        new InitializerHarness(
            new FixedStaticDataLayout(0),
            imports,
            addresses,
            new RecordingRuntimeCoreInitializer()).Initialize(
                recordingCode,
                new RuntimeInitializationPlan(
                    512,
                    plan,
                    new RuntimeImportSelection(
                        WasmModuleProfile.CoreApplication,
                        IncludeTerminalExceptionReporter: true,
                        IncludeStackTrace: true))
                );
        var instructions = instructionWriter.ToInstructions();

        Assert.Contains(instructions, instruction =>
            instruction.Opcode == WasmOpcodes.Call &&
            instruction.Operand.UnsignedValue == (uint)imports.Resolve(
                RuntimeImportSymbol.StackTraceInitialize,
                new RuntimeImportSelection(
                    WasmModuleProfile.CoreApplication,
                    IncludeTerminalExceptionReporter: true,
                    IncludeStackTrace: true)));
        Assert.Contains(instructions, instruction =>
            instruction.Opcode == WasmOpcodes.I32Constant &&
            instruction.Operand.SignedValue == 29);
        Assert.Contains(instructions, instruction =>
            instruction.Opcode == WasmOpcodes.I32Constant &&
            instruction.Operand.SignedValue == 31);
        // Frame text comes from the method-symbols sidecar, which CoreLib registers (issue 225).
        Assert.DoesNotContain(instructions, instruction =>
            instruction.Opcode == WasmOpcodes.Call &&
            instruction.Operand.UnsignedValue == (uint)imports.Resolve(
                RuntimeImportSymbol.StackTraceRegisterSymbol,
                new RuntimeImportSelection(
                    WasmModuleProfile.CoreApplication,
                    IncludeTerminalExceptionReporter: true,
                    IncludeStackTrace: true)));
    }

    // CoreLib finds the sidecar descriptor through a static word the initializer fills, as wide as an address.
    [Theory]
    [InlineData(4, WasmOpcodes.I32Store)]
    [InlineData(8, WasmOpcodes.I64Store)]
    public void TheSidecarDescriptorAddressIsStoredInItsCoreLibWord(int addressSize, byte store)
    {
        var instructionWriter = new EmitterTestSupport.RecordingInstructionWriter();
        var addresses = new RecordingAddressEmitter();
        var code = new GeneratedFunctionWriterFactory().Create();
        new InitializerHarness(
            new FixedStaticDataLayout(0),
            WasmRuntimeImports.CreateCatalog(),
            addresses,
            new RecordingRuntimeCoreInitializer(),
            addressSize == 8 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32).Initialize(
                new GeneratedFunctionWriterLease(code.Bytes, code.Snapshots, instructionWriter),
                new RuntimeInitializationPlan(512, StackTraceMethodPlan.Disabled)
                {
                    SidecarSlotAddress = 600,
                    SidecarDescriptorAddress = 700,
                });

        Assert.Equal([600, 700], addresses.Constants.Where(value => value is 600 or 700));
        Assert.Contains(instructionWriter.ToInstructions(), instruction => instruction.Opcode == store);
    }

    // A component's instantiation calls this function and may not wait, so it runs no managed
    // code: the planned module initializers are left to the entry initializer.
    [Fact]
    public void StateInitializationRunsNoModuleInitializer()
    {
        var code = new GeneratedFunctionWriterFactory().Create();
        var instructionWriter = new EmitterTestSupport.RecordingInstructionWriter();
        var recordingCode = new GeneratedFunctionWriterLease(
            code.Bytes,
            code.Snapshots,
            instructionWriter);
        var addresses = new RecordingAddressEmitter();
        var plan = TestRuntimeInitialization.Create(512) with
        {
            ModuleInitializers = [new ModuleInitializerCall(256, 37)],
            TypeCapacity = 4099,
        };
        var core = new RecordingRuntimeCoreInitializer();

        new InitializerHarness(
            new FixedStaticDataLayout(0),
            WasmRuntimeImports.CreateCatalog(),
            addresses,
            core).Initialize(recordingCode, plan);
        var instructions = instructionWriter.ToInstructions();

        Assert.Equal(4099, core.TypeCapacity);
        Assert.DoesNotContain(256, addresses.Constants);
        Assert.DoesNotContain(instructions, instruction =>
            instruction.Opcode == WasmOpcodes.Call &&
            instruction.Operand.UnsignedValue == 37);
        Assert.DoesNotContain(instructions, instruction => instruction.Opcode == WasmOpcodes.I32Store);
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void CallbackReadinessPublishesAfterStaticRoots(
        WasmTarget target)
    {
        var code = new GeneratedFunctionWriterFactory().Create();
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        var recordingCode = new GeneratedFunctionWriterLease(
            code.Bytes,
            code.Snapshots,
            writer);
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var imports = WasmRuntimeImports.CreateCatalog();
        var plan = TestRuntimeInitialization.Create(512) with
        {
            NativeCallbackReadinessAddress = 300,
        };

        new InitializerHarness(
            new FixedStaticDataLayout(200),
            imports,
            new AddressInstructionEmitter(layouts),
            new RecordingRuntimeCoreInitializer()).Initialize(recordingCode, plan);

        var instructions = writer.ToInstructions();
        var rootRegistration = Enumerable.Range(0, instructions.Length).Single(index =>
            instructions[index].Opcode == WasmOpcodes.Call &&
            instructions[index].Operand.UnsignedValue == (uint)imports.Resolve(
                RuntimeImportSymbol.RegisterStaticRoots));
        var readinessStore = Enumerable.Range(0, instructions.Length).Single(index =>
            instructions[index].Opcode == WasmOpcodes.I32Store);

        Assert.True(rootRegistration < readinessStore);
        Assert.Equal(WasmOpcodes.I32Constant, instructions[readinessStore - 1].Opcode);
        Assert.Equal(1, instructions[readinessStore - 1].Operand.SignedValue);
        var address = instructions[readinessStore - 2];
        Assert.Equal(
            target == WasmTarget.Wasm32
                ? WasmOpcodes.I32Constant
                : WasmOpcodes.I64Constant,
            address.Opcode);
        if (target == WasmTarget.Wasm32)
        {
            Assert.Equal(300, address.Operand.SignedValue);
        }
        else
        {
            Assert.Equal(300, address.Operand.Signed64Value);
        }
    }

    // A component's instantiation and its entry point both call this function, as does each call of an export.
    [Fact]
    public void EverythingAfterTheRuntimeCoreRunsOnlyWhenThatCallInitializedIt()
    {
        var code = new GeneratedFunctionWriterFactory().Create();
        var writer = new EmitterTestSupport.RecordingInstructionWriter();
        var core = new RecordingRuntimeCoreInitializer();

        new InitializerHarness(
            new FixedStaticDataLayout(200) { TypeTableAddress = new(ProgramNumberKind.TypeTable, 280) },
            WasmRuntimeImports.CreateCatalog(),
            new RecordingAddressEmitter(),
            core).Initialize(
                new GeneratedFunctionWriterLease(code.Bytes, code.Snapshots, writer),
                TestRuntimeInitialization.Create(512) with { NativeCallbackReadinessAddress = 300 });

        // The core initializer, which the test's double leaves out, puts the condition on the stack.
        var instructions = writer.ToInstructions();
        Assert.Equal(512, core.StaticDataEnd);
        Assert.Equal(WasmOpcodes.If, instructions[0].Opcode);
        Assert.Equal(1, instructions.Count(instruction => instruction.Opcode == WasmOpcodes.If));
        Assert.Equal([WasmOpcodes.End, WasmOpcodes.End], instructions[^2..].Select(instruction => instruction.Opcode));
        Assert.Equal(2, instructions.Count(instruction => instruction.Opcode == WasmOpcodes.End));
        Assert.Equal(2, instructions.Count(instruction => instruction.Opcode == WasmOpcodes.Call));
        Assert.Equal(1, instructions.Count(instruction => instruction.Opcode == WasmOpcodes.I32Store));
    }

    private static byte[] Emit(
        WasmTargetLayout target,
        RuntimeImportCatalog runtimeImports,
        StackTraceMethodPlan? stackTraceMethods = null)
    {
        var layouts = new RecordingLayoutProvider(target);
        return EmitterTestSupport.CreateRuntimeInitializerFunctionEmitter(
            layouts,
            runtimeImports).Emit(new RuntimeInitializationPlan(
                512,
                stackTraceMethods ?? StackTraceMethodPlan.Disabled));
    }

    private static byte[] Calls(byte[] code) => [.. code
        .Select((value, index) => (value, index))
        .Where(item => item.value == WasmOpcodes.Call && item.index + 1 < code.Length)
        .Select(item => code[item.index + 1])];

    private static byte Call(int index) => checked((byte)index);

    // Runs the emitter against the test's writer so its instructions can be inspected.
    private sealed class InitializerHarness(
        IStaticDataLayout staticData,
        IRuntimeImportResolver imports,
        IAddressInstructionEmitter addresses,
        IRuntimeCoreInitializer core,
        WasmTargetLayout? target = null)
    {
        public void Initialize(GeneratedFunctionWriterLease code, RuntimeInitializationPlan plan) =>
            new RuntimeInitializerFunctionEmitter(
                new RecordingLayoutProvider(target ?? WasmTargetLayout.Wasm32),
                staticData,
                imports,
                addresses,
                core,
                new TypeObjectRegistrationEmitter(imports, addresses),
                new FixedWriterFactory(code)).Emit(plan);
    }

    private sealed class FixedWriterFactory(GeneratedFunctionWriterLease code) : IGeneratedFunctionWriterFactory
    {
        public GeneratedFunctionWriterLease Create() => code;
    }

    private sealed class FixedStaticDataLayout(int rootTable) : IStaticDataLayout
    {
        public int StaticDataEnd => 0;
        public int StaticRootTableAddress => rootTable;
        public ImmutableArray<DataSegment> DataSegments => [];
        public ProgramNumber TypeTableAddress { get; init; }
        public ImmutableArray<TypeObjectRun> TypeObjectRuns { get; init; } = [];
        public ProgramNumber TypeObjectCacheAddress { get; init; }
        public int SharedArrayTargetsAddress { get; init; }
        public int SharedArrayTargetCount { get; init; }

        public StringLayout GetStringLayout(string value) =>
            throw new NotSupportedException();
    }

    private sealed class RecordingRuntimeImportResolver : IRuntimeImportResolver
    {
        public List<RuntimeImportSymbol> Symbols { get; } = [];

        public int Resolve(RuntimeImportSymbol symbol)
        {
            Symbols.Add(symbol);
            return (int)symbol;
        }

        public int Resolve(RuntimeImportSymbol symbol, WasmModuleProfile profile) =>
            Resolve(symbol);

        public ImmutableArray<WasmFunctionImport> Resolve(WasmModuleProfile profile) => [];
    }

    private sealed class RecordingAddressEmitter : IAddressInstructionEmitter
    {
        public void Emit(IWasmInstructionWriter code, ProgramNumber address) => Emit(code, address.Value + address.Offset);

        public List<int> Constants { get; } = [];

        public void Emit(IWasmInstructionWriter code, int constant) =>
            Constants.Add(constant);

        public void Emit(IWasmInstructionWriter code, AddressOperation operation) =>
            throw new NotSupportedException();
    }

    private sealed class RecordingRuntimeCoreInitializer : IRuntimeCoreInitializer
    {
        public int? StaticDataEnd { get; private set; }

        public int? TypeCapacity { get; private set; }

        public void Initialize(GeneratedFunctionWriterLease code, int staticDataEnd, int? typeCapacity) =>
            (StaticDataEnd, TypeCapacity) = (staticDataEnd, typeCapacity);
    }
}
