// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class StackTraceFrameLocationEmitter(
    IRuntimeImportResolver runtimeImports) : IStackTraceFrameLocationEmitter
{
    public void Update(
        IWasmInstructionWriter code,
        ProgramNumber methodId,
        ProgramNumber symbolId,
        RuntimeImportSelection runtimeImportSelection)
    {
        ArgumentNullException.ThrowIfNull(code);
        if (methodId.IsNone) throw new ArgumentOutOfRangeException(nameof(methodId));
        if (symbolId.IsNone) throw new ArgumentOutOfRangeException(nameof(symbolId));
        code.Write(WasmInstruction.Constant(methodId, wide: false));
        code.Write(WasmInstruction.Constant(symbolId, wide: false));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
                RuntimeImportSymbol.StackTraceFrameLocation,
                runtimeImportSelection))));
    }
}
