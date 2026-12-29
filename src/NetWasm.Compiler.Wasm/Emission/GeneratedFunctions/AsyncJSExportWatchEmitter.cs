// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// Asks the task behind a handle to tell the host when it completes (CoreLib's Task.NotifyJavaScriptInterop).
internal sealed class AsyncJSExportWatchEmitter(
    IRuntimeImportResolver runtimeImports,
    IGeneratedFunctionWriterFactory writers) : IAsyncJSExportWatchEmitter
{
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));
    private readonly IGeneratedFunctionWriterFactory _writers = writers ?? throw new ArgumentNullException(nameof(writers));

    public byte[] Emit(int notifyFunctionIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(notifyFunctionIndex);
        var code = _writers.Create();
        code.Bytes.Write([0]);
        Write(WasmOpcodes.LocalGet, 0);
        Write(WasmOpcodes.Call, _runtimeImports.Resolve(RuntimeImportSymbol.HandleGet));
        Write(WasmOpcodes.LocalGet, 0);
        Write(WasmOpcodes.Call, notifyFunctionIndex);
        code.Instructions.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        return code.Snapshots.Read();

        void Write(byte opcode, int operand) =>
            code.Instructions.Write(WasmInstruction.WithOperand(opcode, WasmInstructionOperand.Unsigned((uint)operand)));
    }
}
