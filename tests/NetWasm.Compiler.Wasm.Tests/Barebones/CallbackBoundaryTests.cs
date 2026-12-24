// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

using static EmitterTestSupport;

public sealed class CallbackBoundaryTests
{
    private static readonly RuntimeImportSelection Selection = new(WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: true);

    // An export of a barebones module runs its method and nothing else.
    [Theory]
    [InlineData(CliValueKind.I4)]
    [InlineData(CliValueKind.Void)]
    public void ABarebonesBoundaryIsTheBodyAndItsResult(CliValueKind result)
    {
        var code = new RecordingInstructionWriter();

        new BarebonesCallbackBoundaryEmitter().Emit(code, new(ModuleDataPlan.Empty, Selection, 3, result, 2), () => Body(code));

        var instructions = code.ToInstructions();
        Assert.Equal(result == CliValueKind.Void ? [WasmOpcodes.Drop] : [WasmOpcodes.Drop, WasmOpcodes.LocalGet],
            instructions.Select(static instruction => instruction.Opcode));
        if (result != CliValueKind.Void) Assert.Equal(2u, instructions[1].Operand.UnsignedValue);
    }

    [Fact]
    public void ARuntimeBoundaryTrapsBeforeTheRuntimeIsReadyAndReportsWhatEscapes()
    {
        var layouts = new RecordingLayoutProvider();
        var imports = WasmRuntimeImports.CreateCatalog();
        var terminal = new RecordingTerminalBoundary();
        var code = new RecordingInstructionWriter();
        var boundary = new NativeCallbackBoundaryEmitter(imports, new AddressInstructionEmitter(layouts), terminal);

        boundary.Emit(code, new(ModuleDataPlan.Empty with { NativeCallbackReadinessAddress = 256 }, Selection, 3, CliValueKind.I4, 2),
            () => Body(code));

        var instructions = code.ToInstructions();
        Assert.Equal(
        [
            WasmOpcodes.I32Constant, WasmOpcodes.I32Load, WasmOpcodes.I32EqualZero, WasmOpcodes.If, WasmOpcodes.Unreachable,
            WasmOpcodes.End, WasmOpcodes.Drop,
        ], instructions.Select(static instruction => instruction.Opcode));
        Assert.Equal(256, instructions[0].Operand.SignedValue);
        Assert.Equal([3, 4, 5, 6, 7, 8, 9], terminal.Locals);
        Assert.Equal((CliValueKind.I4, 2), terminal.Result);
        Assert.Equal(
            (imports.Resolve(RuntimeImportSymbol.ManagedTerminalExceptionReport, Selection),
                (int?)imports.Resolve(RuntimeImportSymbol.ManagedTerminalExceptionRaise, Selection)),
            terminal.Functions);
    }

    [Fact]
    public void ARuntimeBoundaryNeedsAPlannedReadinessWord()
    {
        var terminal = new RecordingTerminalBoundary();
        var boundary = new NativeCallbackBoundaryEmitter(
            WasmRuntimeImports.CreateCatalog(), new AddressInstructionEmitter(new RecordingLayoutProvider()), terminal);

        Assert.Throws<InvalidOperationException>(() => boundary.Emit(
            new RecordingInstructionWriter(), new(ModuleDataPlan.Empty, Selection, 3, CliValueKind.I4, 2), static () => { }));
        Assert.Empty(terminal.Locals);
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var addresses = new AddressInstructionEmitter(new RecordingLayoutProvider());
        var terminal = new RecordingTerminalBoundary();
        Assert.Throws<ArgumentNullException>("runtimeImports", () => new NativeCallbackBoundaryEmitter(null!, addresses, terminal));
        Assert.Throws<ArgumentNullException>("addresses", () => new NativeCallbackBoundaryEmitter(imports, null!, terminal));
        Assert.Throws<ArgumentNullException>("terminalExceptions", () => new NativeCallbackBoundaryEmitter(imports, addresses, null!));
        var boundary = new NativeCallbackBoundary(ModuleDataPlan.Empty, Selection, 3, CliValueKind.I4, 2);
        foreach (INativeCallbackBoundaryEmitter emitter in new INativeCallbackBoundaryEmitter[]
            { new NativeCallbackBoundaryEmitter(imports, addresses, terminal), new BarebonesCallbackBoundaryEmitter() })
        {
            Assert.Throws<ArgumentNullException>("code", () => emitter.Emit(null!, boundary, static () => { }));
            Assert.Throws<ArgumentNullException>("boundary", () => emitter.Emit(new RecordingInstructionWriter(), null!, static () => { }));
            Assert.Throws<ArgumentNullException>("emitBody", () => emitter.Emit(new RecordingInstructionWriter(), boundary, null!));
        }
    }

    private static void Body(RecordingInstructionWriter code) => code.Write(WasmInstruction.NoOperand(WasmOpcodes.Drop));

    private sealed class RecordingTerminalBoundary : IManagedTerminalExceptionBoundaryEmitter
    {
        public int[] Locals { get; private set; } = [];
        public (CliValueKind Type, int Local) Result { get; private set; }
        public (int Report, int? Raise) Functions { get; private set; }

        public void Emit(IWasmInstructionWriter code, int exceptionLocal, int rootFrameLocal, int typeIdLocal, int messageLocal,
            int messageLengthLocal, int stackTraceLocal, int stackTraceLengthLocal, CliValueKind resultType, int resultLocal,
            int reportFunctionIndex, int? raiseFunctionIndex, Action emitBody, int? exceptionObserverFunctionIndex = null)
        {
            Locals = [exceptionLocal, rootFrameLocal, typeIdLocal, messageLocal, messageLengthLocal, stackTraceLocal, stackTraceLengthLocal];
            Result = (resultType, resultLocal);
            Functions = (reportFunctionIndex, raiseFunctionIndex);
            emitBody();
        }
    }
}
