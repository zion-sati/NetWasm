// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

internal sealed class LibraryArrayAllocationCallEmitter(IAddressInstructionEmitter addresses) : IArrayAllocationCallEmitter
{
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public void Emit(IWasmInstructionWriter code, ObjectAllocationPolicy policy, ArrayAllocation array)
    {
        ArgumentNullException.ThrowIfNull(code);
        _addresses.Emit(code, array.ElementSize);
        code.Write(WasmInstruction.Constant(array.TypeId, wide: false));
        code.Write(WasmInstruction.Constant(array.ElementTypeId, wide: false));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)policy.Library.Array.Value)));
    }
}
