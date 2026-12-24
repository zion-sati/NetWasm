// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

internal interface IAsyncExportUnwindEmitter
{
    // Runs what emitBody writes so that, when it throws, every frame it left behind is unwound and the exception goes on.
    void Emit(IWasmInstructionWriter code, AsyncExport export, AsyncExportFrame frame, Action emitBody);
}
