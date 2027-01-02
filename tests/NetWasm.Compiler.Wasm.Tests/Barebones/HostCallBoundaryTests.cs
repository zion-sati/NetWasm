// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

using static EmitterTestSupport;

public sealed class HostCallBoundaryTests
{
    [Theory]
    [InlineData(CliValueKind.I4, (byte)0x7f)]
    [InlineData(CliValueKind.Void, WasmOpcodes.EmptyBlockType)]
    public void WhatAHostThrowsRaisesJSException(CliValueKind result, byte blockType)
    {
        var code = new RecordingInstructionWriter();
        var exceptions = new RecordingExceptions();
        var boundary = new HostCallBoundaryEmitter(new RecordingLayoutProvider(), exceptions);

        boundary.Emit(code, result, OptionalFunctionIndex.At(7), () => Call(code));

        var instructions = code.ToInstructions();
        Assert.Equal([WasmOpcodes.Block, WasmOpcodes.Block, WasmOpcodes.TryTable, WasmOpcodes.Call, WasmOpcodes.End, WasmOpcodes.Branch,
            WasmOpcodes.End], instructions.Take(7).Select(static instruction => instruction.Opcode));
        Assert.Equal([WasmOpcodes.Unreachable, WasmOpcodes.End], instructions.TakeLast(2).Select(static instruction => instruction.Opcode));
        Assert.Equal(WasmInstructionOperand.BlockType(blockType), instructions[0].Operand);
        Assert.Equal((ManagedExceptionKind.JSException, OptionalFunctionIndex.At(7)), Assert.Single(exceptions.Raised));
    }

    [Fact]
    public void ABarebonesCallIsOnlyTheCall()
    {
        var code = new RecordingInstructionWriter();

        new BarebonesHostCallBoundaryEmitter().Emit(code, CliValueKind.I4, OptionalFunctionIndex.Missing, () => Call(code));

        Assert.Equal(WasmOpcodes.Call, Assert.Single(code.ToInstructions()).Opcode);
    }

    [Fact]
    public void NothingABarebonesModuleCallsCollects() =>
        Assert.Empty(new NoCollectingImports().Resolve(new RuntimeImportSelection(WasmModuleProfile.CoreApplication, false)));

    [Fact]
    public void EveryPartIsRequired()
    {
        var layouts = new RecordingLayoutProvider();
        var boundary = new HostCallBoundaryEmitter(layouts, new RecordingExceptions());
        var code = new RecordingInstructionWriter();
        Assert.Throws<ArgumentNullException>("layouts", () => new HostCallBoundaryEmitter(null!, new RecordingExceptions()));
        Assert.Throws<ArgumentNullException>("exceptions", () => new HostCallBoundaryEmitter(layouts, null!));
        Assert.Throws<ArgumentNullException>("code", () => { boundary.Emit(null!, CliValueKind.I4, default, static () => { }); });
        Assert.Throws<ArgumentNullException>("emitCall", () => { boundary.Emit(code, CliValueKind.I4, default, null!); });
        Assert.Throws<ArgumentNullException>("emitCall", () =>
        {
            new BarebonesHostCallBoundaryEmitter().Emit(code, CliValueKind.I4, default, null!);
        });
    }

    private static void Call(RecordingInstructionWriter code) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(4)));

    private sealed class RecordingExceptions : IImplicitExceptionEmitter
    {
        public List<(ManagedExceptionKind Kind, OptionalFunctionIndex Function)> Raised { get; } = [];

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) =>
            Raised.Add((kind, throwFunctionIndex));
    }
}
