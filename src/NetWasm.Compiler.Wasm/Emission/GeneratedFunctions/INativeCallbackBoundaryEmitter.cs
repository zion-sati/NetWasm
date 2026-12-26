// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

// Writes the body of a function native code or a host calls with what has to happen around it: before the program is
// ready, and when an exception leaves it. The body stores its result in the result local, and the result is on the stack
// afterward.
internal interface INativeCallbackBoundaryEmitter
{
    void Emit(IWasmInstructionWriter code, NativeCallbackBoundary boundary, Action emitBody);
}

// FirstLocal is the first of the locals LocalKinds lists, which the boundary may use.
internal sealed record NativeCallbackBoundary(
    ModuleDataPlan ModuleData,
    RuntimeImportSelection RuntimeImports,
    int FirstLocal,
    CliValueKind ResultType,
    int ResultLocal);
