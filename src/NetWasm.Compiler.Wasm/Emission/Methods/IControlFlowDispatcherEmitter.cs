// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Emission.Methods;

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Encoding;

internal interface IControlFlowDispatcherEmitter
{
    // Writes the dispatcher's code as it is enumerated, and yields each exit body where it goes; the caller emits the
    // body before it moves on. A body's code may hold dispatchers of its own, so the caller, not this emitter, holds
    // the nesting (on a heap stack, where the structured code is as deep as the engine's stack is not).
    IEnumerable<DispatcherExitBody> Emit(
        IWasmInstructionWriter code,
        ControlFlowDispatcherEmissionRequest request,
        Action<StructuredDispatcherBlock> emitBlock,
        Action<StructuredDispatcherBlock> emitCondition);
}

// An exit body to emit, inside LabelDepth labels the dispatcher opened.
internal readonly record struct DispatcherExitBody(StructuredSequence Body, int LabelDepth);
