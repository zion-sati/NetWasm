// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// The library's allocation methods stop the program when there is no memory left, so each of them returns an object.
internal sealed class NoAllocationFailureCheck : IAllocationFailureCheckEmitter
{
    public void Emit(IWasmInstructionWriter code, int objectLocal, OptionalFunctionIndex throwFunction)
    {
    }
}
