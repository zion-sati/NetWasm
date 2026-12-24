// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

internal sealed class AsyncExportFinalizerEmitter(IRuntimeImportCallEmitter runtime, IReferenceComparisonEmitter comparisons)
    : IAsyncExportFinalizerEmitter
{
    private readonly IRuntimeImportCallEmitter _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
    private readonly IReferenceComparisonEmitter _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public void Emit(IWasmInstructionWriter code, AsyncExportFrame frame, RuntimeImportSelection runtimeImports)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(frame);
        _runtime.Emit(code, RuntimeImportSymbol.FinalizerSafepoint, runtimeImports);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalTee, WasmInstructionOperand.Unsigned((uint)frame.FinalizerExceptionLocal)));
        _comparisons.Emit(code, ReferenceComparison.EqualZero);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Else));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)frame.FinalizerExceptionLocal)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Throw, WasmInstructionOperand.Unsigned(0)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }
}
