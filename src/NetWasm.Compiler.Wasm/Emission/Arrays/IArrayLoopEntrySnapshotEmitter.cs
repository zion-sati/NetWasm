// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal interface IArrayLoopEntrySnapshotEmitter
{
    // Reads the metadata of the arrays the plan names for the loop, before the loop starts.
    void Emit(IWasmInstructionWriter code, MethodEmissionContext context, StructuredBlockId loopCondition);
}
