// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal interface IDispatchTargetEmitter
{
    // Runs one target of the call on its receiver and leaves the result in the call's stack local.
    void Emit(DispatchCall call, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices);
}
