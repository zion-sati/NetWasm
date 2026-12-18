// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class RectangularArrayFailureEmitterTests
{
    [Fact]
    public void EachFailureLeavesTheBlocksBeforeItsException()
    {
        var exceptions = new RecordingExceptions();
        var writer = new RecordingInstructionWriter();
        var addressRead = 0;

        new RectangularArrayFailureEmitter(exceptions).Emit(
            writer,
            () =>
            {
                addressRead++;
                writer.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(7)));
            },
            [ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.Overflow, ManagedExceptionKind.ArgumentOutOfRange],
            default);

        var code = writer.ToInstructions();
        Assert.Equal(1, addressRead);
        Assert.Equal(
            [ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.Overflow, ManagedExceptionKind.ArgumentOutOfRange],
            exceptions.Kinds);
        Assert.Equal(3, code.Count(i => i.Opcode == WasmOpcodes.Block));
        Assert.Equal(3, code.Count(i => i.Opcode == WasmOpcodes.End));
        var table = Assert.Single(code, i => i.Opcode == WasmOpcodes.BranchTable);
        // Failure n leaves n blocks, so the nth exception follows the nth end; anything else is failure 0's.
        Assert.Equal([0u, 1u, 2u], table.Operand.BranchTableTargets);
        Assert.Equal(0u, table.Operand.BranchTableDefault);
        Assert.Equal(WasmOpcodes.I32Load, code[code.IndexOf(table) - 1].Opcode);
    }

    [Fact]
    public void FailuresThrowingTheSameExceptionShareItsBlock()
    {
        var exceptions = new RecordingExceptions();
        var writer = new RecordingInstructionWriter();

        new RectangularArrayFailureEmitter(exceptions).Emit(
            writer,
            () => writer.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(7))),
            [ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.Overflow, ManagedExceptionKind.OutOfMemory],
            default);

        var table = Assert.Single(writer.ToInstructions(), i => i.Opcode == WasmOpcodes.BranchTable);
        Assert.Equal([ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.Overflow], exceptions.Kinds);
        Assert.Equal([0u, 1u, 0u], table.Operand.BranchTableTargets);
    }

    [Fact]
    public void OneExceptionNeedsNoTable()
    {
        var exceptions = new RecordingExceptions();
        var writer = new RecordingInstructionWriter();

        new RectangularArrayFailureEmitter(exceptions).Emit(
            writer,
            () => throw new InvalidOperationException("one exception reads no failure"),
            [ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.OutOfMemory],
            default);

        Assert.Empty(writer.ToInstructions());
        Assert.Equal([ManagedExceptionKind.OutOfMemory], exceptions.Kinds);
    }

    private sealed class RecordingExceptions : IImplicitExceptionEmitter
    {
        public List<ManagedExceptionKind> Kinds { get; } = [];

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex) =>
            Kinds.Add(kind);
    }
}
