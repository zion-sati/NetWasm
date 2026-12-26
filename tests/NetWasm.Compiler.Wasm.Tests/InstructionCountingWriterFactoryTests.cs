// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class InstructionCountingWriterFactoryTests
{
    [Fact]
    public void CountsInstructionsWrittenThroughTheCreatedWriter()
    {
        var output = new EmitterTestSupport.RecordingInstructionWriter();
        var writer = new InstructionCountingWriterFactory(new NoIntegerConstantLog()).Create(output);

        writer.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        writer.Write(WasmInstruction.NoOperand(WasmOpcodes.End));

        Assert.Equal(2, writer.InstructionCount);
    }

    [Fact]
    public void RecordsEachCallWithItsSite()
    {
        var writer = new InstructionCountingWriterFactory(new NoIntegerConstantLog()).Create(new EmitterTestSupport.RecordingInstructionWriter());

        writer.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(4)) with { CallSite = 9 });
        writer.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(5)) with { CallSite = 8 });
        writer.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned(6)));

        Assert.Equal([new EmittedCall(4, 9), new EmittedCall(6, 0)], writer.Calls);
        Assert.Equal(3, writer.InstructionCount);
    }

    [Fact]
    public void RejectsAMissingUnderlyingWriter()
    {
        Assert.Throws<ArgumentNullException>("constants", () => new InstructionCountingWriterFactory(null!));
        Assert.Throws<ArgumentNullException>(() =>
            new InstructionCountingWriterFactory(new NoIntegerConstantLog()).Create(null!));
    }

    [Fact]
    public void RejectsAMissingInstruction()
    {
        var writer = new InstructionCountingWriterFactory(new NoIntegerConstantLog()).Create(
            new EmitterTestSupport.RecordingInstructionWriter());

        Assert.Throws<ArgumentNullException>(() => writer.Write(null!));
    }
}
