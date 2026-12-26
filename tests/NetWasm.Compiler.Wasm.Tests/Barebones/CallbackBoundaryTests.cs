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
        var terminal = new RecordingUnhandledExceptionBoundary();
        var code = new RecordingInstructionWriter();
        var boundary = new NativeCallbackBoundaryEmitter(new AddressInstructionEmitter(layouts), terminal);

        boundary.Emit(code, new(ModuleDataPlan.Empty with { NativeCallbackReadinessAddress = 256 }, Selection, 3, CliValueKind.I4, 2),
            () => Body(code));

        var instructions = code.ToInstructions();
        Assert.Equal(
        [
            WasmOpcodes.I32Constant, WasmOpcodes.I32Load, WasmOpcodes.I32EqualZero, WasmOpcodes.If, WasmOpcodes.Unreachable,
            WasmOpcodes.End, WasmOpcodes.Drop,
        ], instructions.Select(static instruction => instruction.Opcode));
        Assert.Equal(256, instructions[0].Operand.SignedValue);
        Assert.Equal(new UnhandledExceptionBoundary(Selection, FirstLocal: 3, CliValueKind.I4, ResultLocal: 2, WithinProgram: true), terminal.Boundary);
    }

    [Fact]
    public void ARuntimeBoundaryNeedsAPlannedReadinessWord()
    {
        var terminal = new RecordingUnhandledExceptionBoundary();
        var boundary = new NativeCallbackBoundaryEmitter(
            new AddressInstructionEmitter(new RecordingLayoutProvider()), terminal);

        Assert.Throws<InvalidOperationException>(() => boundary.Emit(
            new RecordingInstructionWriter(), new(ModuleDataPlan.Empty, Selection, 3, CliValueKind.I4, 2), static () => { }));
        Assert.Null(terminal.Boundary);
    }

    [Fact]
    public void EveryPartIsRequired()
    {
        var addresses = new AddressInstructionEmitter(new RecordingLayoutProvider());
        var terminal = new RecordingUnhandledExceptionBoundary();
        Assert.Throws<ArgumentNullException>("addresses", () => new NativeCallbackBoundaryEmitter(null!, terminal));
        Assert.Throws<ArgumentNullException>("unhandledExceptions", () => new NativeCallbackBoundaryEmitter(addresses, null!));
        var boundary = new NativeCallbackBoundary(ModuleDataPlan.Empty, Selection, 3, CliValueKind.I4, 2);
        foreach (INativeCallbackBoundaryEmitter emitter in new INativeCallbackBoundaryEmitter[]
            { new NativeCallbackBoundaryEmitter(addresses, terminal), new BarebonesCallbackBoundaryEmitter() })
        {
            Assert.Throws<ArgumentNullException>("code", () => emitter.Emit(null!, boundary, static () => { }));
            Assert.Throws<ArgumentNullException>("boundary", () => emitter.Emit(new RecordingInstructionWriter(), null!, static () => { }));
            Assert.Throws<ArgumentNullException>("emitBody", () => emitter.Emit(new RecordingInstructionWriter(), boundary, null!));
        }
    }

    private static void Body(RecordingInstructionWriter code) => code.Write(WasmInstruction.NoOperand(WasmOpcodes.Drop));
}
