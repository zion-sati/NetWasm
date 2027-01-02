// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.MemberExecution;

internal interface IMemberArgumentSlotEmitter
{
    // The address of the argument's element in the call's argument array.
    void Emit(IWasmInstructionWriter code, int argumentsLocal, int index);
}
