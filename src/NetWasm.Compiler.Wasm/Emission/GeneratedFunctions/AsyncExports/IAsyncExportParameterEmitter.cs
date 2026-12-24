// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

internal interface IAsyncExportParameterEmitter
{
    // Converts the parameters into the frames that keep their managed values until the method returns.
    void Emit(IWasmInstructionWriter code, AsyncExport export, AsyncExportFrame frame, OptionalFunctionIndex throwFunction);
}
