// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class StackTraceFrameEntryEmitter(
    IRuntimeImportResolver runtimeImports) : IStackTraceFrameEntryEmitter
{
    public void Enter(
        IWasmInstructionWriter code,
        ProgramNumber methodId,
        RuntimeImportSelection runtimeImportSelection)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (methodId.IsNone) throw new ArgumentOutOfRangeException(nameof(methodId));
        code.Write(WasmInstruction.Constant(methodId, wide: false));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                RuntimeImportSymbol.StackTraceFrameEnter,
                runtimeImportSelection))));
    }
}
