// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal interface IDispatchIntrinsicEmitter
{
    // The code of an intrinsic target, on the call's boxed receiver.
    void Emit(CallEmissionRequest request, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices);
}
