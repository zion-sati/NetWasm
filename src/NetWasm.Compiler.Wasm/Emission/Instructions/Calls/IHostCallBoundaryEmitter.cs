// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

internal interface IHostCallBoundaryEmitter
{
    // Writes the call of a function a host supplies, with what has to happen when the host throws.
    void Emit(IWasmInstructionWriter code, CliValueKind resultType, OptionalFunctionIndex throwFunction, Action emitCall);
}
