// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions;

internal interface IThrowEmitter
{
    // Throws the exception in this local; the code after it never runs.
    void Emit(IWasmInstructionWriter code, MethodEmissionContext context, int exceptionLocal);
}
