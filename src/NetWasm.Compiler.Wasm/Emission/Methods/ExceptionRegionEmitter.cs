// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class ExceptionRegionEmitter(
    IProtectedCodeThrowClassifier throws,
    IUnthrownRegionEmitter unthrown,
    IThrownRegionEmitter thrown) : IExceptionRegionEmitter
{
    public IEnumerable<ExceptionRegionWork> Emit(
        IWasmInstructionWriter code,
        StructuredMethod method,
        StructuredExceptionRegion region,
        MethodEmissionContext context,
        IEntryLookup<StructuredExceptionGroupKey, ExceptionGroupMetadata> exceptionMetadata,
        int? loopBreakDepth = null,
        int? loopContinueDepth = null,
        int? dispatcherContinueDepth = null,
        int? enclosingLeaveDepth = null)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(exceptionMetadata);

        if (!method.ExceptionGroups.TryGetValue(region.Group, out var group))
        {
            throw new InvalidOperationException(
                $"structured exception group '{region.Group.Value}' is not defined");
        }

        return EmitGroup(
            code,
            method,
            group,
            region,
            context,
            exceptionMetadata,
            loopBreakDepth,
            loopContinueDepth,
            dispatcherContinueDepth,
            enclosingLeaveDepth);
    }

    private IEnumerable<ExceptionRegionWork> EmitGroup(
        IWasmInstructionWriter code,
        StructuredMethod method,
        StructuredExceptionGroup group,
        StructuredExceptionRegion region,
        MethodEmissionContext context,
        IEntryLookup<StructuredExceptionGroupKey, ExceptionGroupMetadata> exceptionMetadata,
        int? loopBreakDepth,
        int? loopContinueDepth,
        int? dispatcherContinueDepth,
        int? enclosingLeaveDepth)
    {
        var ownsDefinition = context.EmittedExceptionGroups.Add(group.Id);
        context = context with
        {
            RecordOriginalBlockOwnership = context.RecordOriginalBlockOwnership && ownsDefinition,
        };

        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Constant,
            WasmInstructionOperand.Signed(0)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)context.ExceptionContinuationLocals[group.Id])));
        var work = throws.Classify(method, group)
            ? thrown.Emit(code, method, group, context, exceptionMetadata, region, loopBreakDepth, loopContinueDepth, dispatcherContinueDepth,
                enclosingLeaveDepth)
            : unthrown.Emit(code, method, group, context, exceptionMetadata, region, loopBreakDepth, loopContinueDepth, dispatcherContinueDepth,
                enclosingLeaveDepth);
        foreach (var item in work) yield return item;
    }
}
