// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal interface IArrayFirstAccessEmitter
{
    // Reads what the array's snapshot holds where the instruction is the first access after the slot's store; it has the
    // array checked for null.
    void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, int arrayLocal);
}
