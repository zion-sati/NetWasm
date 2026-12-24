// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

internal interface IAsyncExportFinalizerEmitter
{
    // Runs the finalizers waiting for a safepoint, and throws what one of them threw.
    void Emit(IWasmInstructionWriter code, AsyncExportFrame frame, RuntimeImportSelection runtimeImports);
}
