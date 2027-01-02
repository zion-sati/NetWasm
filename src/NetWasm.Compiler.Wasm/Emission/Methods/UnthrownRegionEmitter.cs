// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// Only the protected code's own end and its leaves reach the handler of a finally, which is then straight code after it. No other
// handler runs.
internal sealed class UnthrownRegionEmitter(
    IProtectedPartsEmitter protectedParts,
    INormalContinuationEmitter continuations) : IUnthrownRegionEmitter
{
    private readonly IProtectedPartsEmitter _protectedParts = protectedParts ?? throw new ArgumentNullException(nameof(protectedParts));
    private readonly INormalContinuationEmitter _continuations = continuations ?? throw new ArgumentNullException(nameof(continuations));

    public IEnumerable<ExceptionRegionWork> Emit(
        IWasmInstructionWriter code,
        StructuredMethod method,
        StructuredExceptionGroup group,
        MethodEmissionContext context,
        IEntryLookup<StructuredExceptionGroupKey, ExceptionGroupMetadata> exceptionMetadata,
        StructuredExceptionRegion region,
        int? loopBreakDepth,
        int? loopContinueDepth,
        int? dispatcherContinueDepth,
        int? enclosingLeaveDepth)
    {
        foreach (var work in _protectedParts.Emit(code, method, group, context, exceptionMetadata))
        {
            yield return work;
        }
        if (group.Clauses[0].Kind == CilExceptionRegionKind.Finally)
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Block,
                WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
            yield return ExceptionRegionWork.Sequence(
                group.Clauses[0].HandlerBody,
                context with { ActiveExceptionGroup = group, InFinallyHandler = true, BranchesToHandlerEnd = false },
                null,
                null,
                0);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        }
        foreach (var work in _continuations.Emit(
            code,
            group,
            context,
            region,
            loopBreakDepth,
            loopContinueDepth,
            dispatcherContinueDepth,
            enclosingLeaveDepth))
        {
            yield return work;
        }
    }
}
