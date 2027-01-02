// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// Nothing has to be ready before an export of a barebones module runs, and no exception leaves it.
internal sealed class BarebonesCallbackBoundaryEmitter : INativeCallbackBoundaryEmitter
{
    public void Emit(IWasmInstructionWriter code, NativeCallbackBoundary boundary, Action emitBody)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(boundary);
        ArgumentNullException.ThrowIfNull(emitBody);
        emitBody();
        if (boundary.ResultType != CliValueKind.Void)
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)boundary.ResultLocal)));
        }
    }
}
