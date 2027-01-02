// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;

internal interface IArrayAllocationCallEmitter
{
    // Takes the length on the stack and leaves the array.
    void Emit(IWasmInstructionWriter code, ObjectAllocationPolicy policy, ArrayAllocation array);
}
