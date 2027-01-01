// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface INormalContinuationEmitter
{
    // Goes where the group's leave selected, once its handler has run.
    IEnumerable<ExceptionRegionWork> Emit(
        IWasmInstructionWriter code,
        StructuredExceptionGroup group,
        MethodEmissionContext context,
        StructuredExceptionRegion region,
        int? loopBreakDepth,
        int? loopContinueDepth,
        int? dispatcherContinueDepth,
        int? enclosingLeaveDepth);
}
