// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

internal interface IAsyncExportCallEmitter
{
    // Calls the method and leaves the task it returns in the frame's task local.
    void Emit(IWasmInstructionWriter code, AsyncExport export, AsyncExportFrame frame, IFunctionIndexResolver functionIndices);
}
