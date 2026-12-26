// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// What the host throws goes through the program to whoever called it, as nothing in the program could catch it.
internal sealed class BarebonesHostCallBoundaryEmitter : IHostCallBoundaryEmitter
{
    public void Emit(IWasmInstructionWriter code, CliValueKind resultType, OptionalFunctionIndex throwFunction, Action emitCall)
    {
        ArgumentNullException.ThrowIfNull(emitCall);
        emitCall();
    }
}
