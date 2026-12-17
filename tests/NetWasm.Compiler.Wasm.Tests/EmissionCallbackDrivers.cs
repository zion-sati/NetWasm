// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

// The exception and structured emitters hand the code nested in them back to their caller, which emits it on a heap
// stack. Unit tests that look at one emitter alone take that code through callbacks instead: these run an emitter to
// completion, giving each piece it yields to the callback as it comes, in the order the caller would emit it.
internal static class EmissionCallbackDrivers
{
    // Each body goes to emitSequence; a nested group is emitted in place the same way.
    public static void Emit(
        this IExceptionRegionEmitter emitter,
        IWasmInstructionWriter code,
        StructuredMethod method,
        StructuredExceptionRegion region,
        MethodEmissionContext context,
        IEntryLookup<StructuredExceptionGroupKey, ExceptionGroupMetadata> exceptionMetadata,
        Action<StructuredSequence, MethodEmissionContext, int?, int?, int?> emitSequence,
        int? loopBreakDepth = null,
        int? loopContinueDepth = null,
        int? dispatcherContinueDepth = null,
        int? enclosingLeaveDepth = null)
    {
        ArgumentNullException.ThrowIfNull(emitSequence);
        foreach (var work in emitter.Emit(
            code,
            method,
            region,
            context,
            exceptionMetadata,
            loopBreakDepth,
            loopContinueDepth,
            dispatcherContinueDepth,
            enclosingLeaveDepth))
        {
            if (work.Body is { } body)
            {
                emitSequence(body, work.Context, work.LoopBreakDepth, work.LoopContinueDepth, work.ExceptionLeaveDepth);
                continue;
            }
            emitter.Emit(
                code,
                method,
                work.Group ?? throw new InvalidOperationException("A work item has neither a body nor a group."),
                work.Context,
                exceptionMetadata,
                emitSequence,
                enclosingLeaveDepth: work.ExceptionLeaveDepth);
        }
    }

    // Blocks are emitted without their context, and each exception region goes to emitExceptionRegion, which yields
    // nothing back.
    public static void Emit(
        this IStructuredControlFlowEmitter emitter,
        IWasmInstructionWriter code,
        StructuredMethod method,
        StructuredSequence sequence,
        MethodEmissionContext context,
        Func<StructuredBlockOccurrence, bool, bool, ConditionValue> emitBlock,
        Action<StructuredExceptionRegion, MethodEmissionContext, int?, int?, int?, int?> emitExceptionRegion,
        int? loopBreakDepth = null,
        int? loopContinueDepth = null,
        int? exceptionLeaveDepth = null,
        int? dispatcherContinueDepth = null) =>
        emitter.Emit(
            code,
            method,
            sequence,
            context,
            emitBlock is null
                ? null!
                : (block, includeConditional, recordOriginal, _) => emitBlock(block, includeConditional, recordOriginal),
            emitExceptionRegion is null
                ? null!
                : (region, regionContext, loopBreak, loopContinue, dispatcherContinue, enclosingLeave) =>
                {
                    emitExceptionRegion(region, regionContext, loopBreak, loopContinue, dispatcherContinue, enclosingLeave);
                    return [];
                },
            loopBreakDepth,
            loopContinueDepth,
            exceptionLeaveDepth,
            dispatcherContinueDepth);
}
