// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.ArrayStores;

internal sealed class RuntimeArrayStoreTypeTest(IRuntimeImportResolver runtimeImports) : IArrayStoreTypeTestEmitter
{
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));

    public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, int valueLocal, Action emitElementTypeId)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(emitElementTypeId);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)valueLocal)));
        emitElementTypeId();
        var selection = request.Target.RuntimeImportSelection;
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)_runtimeImports.Resolve(selection.IsAssignable, selection))));
    }
}
