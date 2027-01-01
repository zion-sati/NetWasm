// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

// Writes a drop where an instruction's roots are published, and keeps whose they were.
internal sealed class MarkingRootPublication : IRootPublicationEmitter
{
    public List<InstructionEmissionRequest> Published { get; } = [];

    public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, bool constructorCall = false)
    {
        Published.Add(request);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Drop));
    }
}
