// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

internal sealed class StaticConstructorCallEmitter : IStaticConstructorCallEmitter
{
    public void Emit(IWasmInstructionWriter code, int constructor)
    {
        ArgumentNullException.ThrowIfNull(code);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)constructor)));
    }
}
