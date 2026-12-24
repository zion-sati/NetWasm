// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission;

// A failed check traps. The module defines no throw function, so its index is not read.
internal sealed class TrappingCheckEmitter : IImplicitExceptionEmitter
{
    public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex)
    {
        ArgumentNullException.ThrowIfNull(code);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
    }
}
