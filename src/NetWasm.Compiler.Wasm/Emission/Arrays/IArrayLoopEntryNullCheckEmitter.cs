// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// Checks, where a pre-test loop starts, the cached arrays its condition would check for null first
// (ArrayMetadataCachingPlan.EntryNullChecks), so the loop's accesses need no checks of their own.
internal interface IArrayLoopEntryNullCheckEmitter
{
    void Emit(IWasmInstructionWriter code, MethodEmissionContext context, StructuredBlockId loopCondition);
}
