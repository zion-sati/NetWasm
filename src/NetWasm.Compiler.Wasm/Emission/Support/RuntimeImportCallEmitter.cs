// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Support;

internal sealed class RuntimeImportCallEmitter(IRuntimeImportResolver runtimeImports) : IRuntimeImportCallEmitter
{
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));

    public void Emit(IWasmInstructionWriter code, RuntimeImportSymbol symbol, RuntimeImportSelection selection)
    {
        ArgumentNullException.ThrowIfNull(code);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)_runtimeImports.Resolve(symbol, selection))));
    }
}
