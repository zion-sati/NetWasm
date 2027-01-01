// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;

internal sealed class ArrayAllocationCallEmitter(IRuntimeImportResolver runtimeImports) : IArrayAllocationCallEmitter
{
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));

    public void Emit(IWasmInstructionWriter code, ObjectAllocationPolicy policy, ArrayAllocation array)
    {
        ArgumentNullException.ThrowIfNull(code);
        code.Write(WasmInstruction.Constant(array.TypeId, wide: false));
        code.Write(WasmInstruction.Constant(array.ElementTypeId, wide: false));
        if (!array.HoldsReferences)
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(array.ElementSize)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)_runtimeImports.Resolve(
            array.HoldsReferences ? RuntimeImportSymbol.AllocateReferenceArray : RuntimeImportSymbol.AllocateValueArray))));
    }
}
