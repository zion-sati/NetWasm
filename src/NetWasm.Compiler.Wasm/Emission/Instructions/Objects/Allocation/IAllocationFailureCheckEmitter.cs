// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;

internal interface IAllocationFailureCheckEmitter
{
    // Throws OutOfMemoryException where the allocation gave `objectLocal` no object.
    void Emit(IWasmInstructionWriter code, int objectLocal, OptionalFunctionIndex throwFunction);
}
