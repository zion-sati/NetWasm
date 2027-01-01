// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IExceptionRegionEmitter
{
    // Writes the group's code as it is enumerated, and yields each piece of structured code inside it where it goes: a
    // protected, handler or continuation body, or a group nested in its protected code. The caller emits each before it
    // moves on. Groups nest as deep as a method's trys, so the caller, not this emitter, holds the nesting (on a heap
    // stack, where the structured code is as deep as the engine's stack is not).
    IEnumerable<ExceptionRegionWork> Emit(
        IWasmInstructionWriter code,
        StructuredMethod method,
        StructuredExceptionRegion region,
        MethodEmissionContext context,
        IEntryLookup<StructuredExceptionGroupKey, ExceptionGroupMetadata> exceptionMetadata,
        int? loopBreakDepth = null,
        int? loopContinueDepth = null,
        int? dispatcherContinueDepth = null,
        int? enclosingLeaveDepth = null);
}

// Structured code inside an exception group, in the context it runs in: a body (Body) whose loop break, loop continue and
// leave targets are so many labels out, or a nested group (Group) whose enclosing leave is ExceptionLeaveDepth labels out.
// ContinuationDepth is set for a continuation's body, which stands so many Wasm blocks inside the code around the region
// and may branch to the labels there.
internal readonly record struct ExceptionRegionWork(
    MethodEmissionContext Context,
    StructuredSequence? Body,
    StructuredExceptionRegion? Group,
    int? LoopBreakDepth,
    int? LoopContinueDepth,
    int? ExceptionLeaveDepth,
    int? ContinuationDepth = null)
{
    public static ExceptionRegionWork Sequence(
        StructuredSequence body,
        MethodEmissionContext context,
        int? loopBreakDepth,
        int? loopContinueDepth,
        int? exceptionLeaveDepth) =>
        new(context, body, null, loopBreakDepth, loopContinueDepth, exceptionLeaveDepth);

    public static ExceptionRegionWork Continuation(
        StructuredSequence body,
        MethodEmissionContext context,
        int depth,
        int? loopBreakDepth,
        int? loopContinueDepth,
        int? exceptionLeaveDepth) =>
        new(context, body, null, loopBreakDepth + depth, loopContinueDepth + depth, exceptionLeaveDepth + depth, depth);

    public static ExceptionRegionWork Nested(
        StructuredExceptionRegion group,
        MethodEmissionContext context,
        int? enclosingLeaveDepth) =>
        new(context, null, group, null, null, enclosingLeaveDepth);
}
