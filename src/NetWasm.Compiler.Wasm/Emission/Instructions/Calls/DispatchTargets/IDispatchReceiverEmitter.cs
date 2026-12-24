// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal interface IDispatchReceiverEmitter
{
    // The local holding the call's receiver, loaded through its address for a constrained call and checked for null
    // unless analysis proved it non-null.
    int Emit(CallEmissionRequest request, IWasmInstructionWriter code);
}
