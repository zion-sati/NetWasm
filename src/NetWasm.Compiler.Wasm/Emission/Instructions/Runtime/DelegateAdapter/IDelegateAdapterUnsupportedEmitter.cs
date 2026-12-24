// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DelegateAdapter;

internal interface IDelegateAdapterUnsupportedEmitter
{
    // Calls the plan's rejection target, which never returns, for an adapter the runtime cannot make.
    void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, ObjectArrayDelegateAdapterPlan plan);
}
