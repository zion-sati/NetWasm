// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class TrapIntrinsicEmitterTests
{
    [Fact]
    public void EmitsUnreachableAlone()
    {
        var emitter = RuntimeIntrinsicEmitterTestFactory.Create(RuntimeIntrinsic.Trap, WasmRuntimeImports.CreateCatalog());
        var writer = new RecordingWriter();

        emitter.Emit(EmitterTestSupport.CreateRuntimeIntrinsicRequest(RuntimeIntrinsic.Trap, []), writer);

        Assert.Equal(WasmOpcodes.Unreachable, Assert.Single(writer.Instructions).Opcode);
    }

    private sealed class RecordingWriter : IWasmInstructionWriter
    {
        public List<WasmInstruction> Instructions { get; } = [];

        public void Write(WasmInstruction instruction) => Instructions.Add(instruction);
    }
}
