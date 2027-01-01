// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IThrownRegionEmitter
{
    // A group whose protected code an exception can leave.
    IEnumerable<ExceptionRegionWork> Emit(
        IWasmInstructionWriter code,
        StructuredMethod method,
        StructuredExceptionGroup group,
        MethodEmissionContext context,
        IEntryLookup<StructuredExceptionGroupKey, ExceptionGroupMetadata> exceptionMetadata,
        StructuredExceptionRegion region,
        int? loopBreakDepth,
        int? loopContinueDepth,
        int? dispatcherContinueDepth,
        int? enclosingLeaveDepth);
}
