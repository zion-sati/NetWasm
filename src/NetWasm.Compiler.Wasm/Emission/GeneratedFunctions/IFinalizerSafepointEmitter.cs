// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal interface IFinalizerSafepointEmitter
{
    // Runs the finalizers that wait, as an entry's work is done.
    void Emit(IWasmInstructionWriter code, RuntimeInitializationPlan initialization);
}
