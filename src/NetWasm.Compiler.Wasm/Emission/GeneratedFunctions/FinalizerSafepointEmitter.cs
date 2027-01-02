// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class FinalizerSafepointEmitter(IRuntimeImportCallEmitter runtime) : IFinalizerSafepointEmitter
{
    private readonly IRuntimeImportCallEmitter _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));

    public void Emit(IWasmInstructionWriter code, RuntimeInitializationPlan initialization)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(initialization);
        var test = initialization.EntryTests?.FinalizersWaitingFunctionIndex;
        if (test is { } waiting)
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)waiting)));
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        }
        _runtime.Emit(code, RuntimeImportSymbol.FinalizerSafepoint, initialization.RuntimeImportSelection);
        if (test is not null) code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }
}
