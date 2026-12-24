// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

// InBoundsIndex.Of returns its index and costs nothing: the index's local is the result's.
public sealed class InBoundsIndexIntrinsicEmitterTests
{
    [Fact]
    public void ReturnsTheIndexItMarks()
    {
        var runtimeImports = WasmRuntimeImports.CreateCatalog();
        var emitter = RuntimeIntrinsicEmitterTestFactory.Create(RuntimeIntrinsic.InBoundsIndex, runtimeImports);
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.InBoundsIndex,
            [CliValueKind.I4, CliValueKind.ManagedReference]);
        var writer = new RecordingWriter();

        emitter.Emit(request, writer);

        Assert.Equal([WasmOpcodes.LocalGet, WasmOpcodes.LocalSet], writer.Instructions.Select(static instruction => instruction.Opcode));
        Assert.All(writer.Instructions, instruction => Assert.Equal((uint)request.Local(0, CliValueKind.I4), instruction.Operand!.UnsignedValue));
    }

    private sealed class RecordingWriter : IWasmInstructionWriter
    {
        public List<WasmInstruction> Instructions { get; } = [];

        public void Write(WasmInstruction instruction) => Instructions.Add(instruction);
    }
}
