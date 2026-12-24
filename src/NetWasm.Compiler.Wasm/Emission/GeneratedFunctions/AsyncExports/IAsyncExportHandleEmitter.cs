// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

internal interface IAsyncExportHandleEmitter
{
    // Makes the handle the host keeps the frame's task by; a null task and a failed allocation throw.
    void Emit(IWasmInstructionWriter code, AsyncExportFrame frame, RuntimeImportSelection runtimeImports, OptionalFunctionIndex throwFunction);
}
