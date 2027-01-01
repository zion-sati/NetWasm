// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.ArrayStores;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// The compiler knows every type of array the program makes and what each holds, so the code compares type ids with those.
internal sealed class ListedArrayStoreTypeTest : IArrayStoreTypeTestEmitter
{
    public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, int valueLocal, Action emitElementTypeId)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(emitElementTypeId);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(0)));
        if (request.Target.ArrayStores.IsEmpty) return;
        var typeId = request.Context.NumericTemporaryI4Second;
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)valueLocal)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, 0)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)typeId)));
        foreach (var (elementTypeId, stored) in request.Target.ArrayStores)
        {
            emitElementTypeId();
            code.Write(WasmInstruction.Constant(elementTypeId, wide: false));
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Equal));
            TypeRunMembership.Emit(code, typeId, stored);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32And));
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Or));
        }
    }
}
