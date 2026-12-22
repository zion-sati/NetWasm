// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal interface IDispatchTargetCallEmitter
{
    // Calls the target's function with the receiver and the call's arguments, and stores its result.
    void Emit(DispatchCall call, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices);
}
