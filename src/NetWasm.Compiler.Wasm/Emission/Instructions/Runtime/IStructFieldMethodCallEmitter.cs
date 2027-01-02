// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal interface IStructFieldMethodCallEmitter
{
    // Calls the core library's method with the fields' addresses and leaves what it returns on the stack.
    void Emit(IWasmInstructionWriter code, IFunctionIndexResolver functionIndices, MethodInstanceModel method,
        ReadOnlySpan<StructFieldAddress> fields);
}
