// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ReportDispatchMissIntrinsicEmitterTests
{
    [Fact]
    public void EmitCallsTheRuntimesReportAtItsSelectedIndex()
    {
        var runtimeImports = WasmRuntimeImports.CreateCatalog();
        var emitter = RuntimeIntrinsicEmitterTestFactory.Create(
            RuntimeIntrinsic.ReportDispatchMiss,
            runtimeImports);
        var request = EmitterTestSupport.CreateRuntimeIntrinsicRequest(
            RuntimeIntrinsic.ReportDispatchMiss,
            []);
        var writer = new RecordingWriter();

        emitter.Emit(request, writer);

        var call = Assert.Single(writer.Instructions);
        Assert.Equal(WasmOpcodes.Call, call.Opcode);
        Assert.Equal(
            (uint)runtimeImports.Resolve(
                RuntimeImportSymbol.ReportDispatchMiss,
                request.Instruction.Target.RuntimeImportSelection),
            call.Operand!.UnsignedValue);
    }

    private sealed class RecordingWriter : IWasmInstructionWriter
    {
        public List<WasmInstruction> Instructions { get; } = [];

        public void Write(WasmInstruction instruction) => Instructions.Add(instruction);
    }
}
