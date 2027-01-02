// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// The runtime searches for the handler, and keeps the exception in flight where a collection finds it.
internal sealed class RuntimeThrownRegionEmitter(
    ITargetLayout layouts,
    IExceptionPayloadBlockEmitter exceptions,
    IExceptionFrameStepEmitter frames,
    IPassThroughCatchLocalFinder passThroughLocals,
    IProtectedPartsEmitter protectedParts,
    INormalContinuationEmitter continuations,
    IRuntimeImportResolver runtimeImports) : IThrownRegionEmitter
{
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
        if (group.Clauses.All(clause => clause.Kind is
                CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter))
        {
            foreach (var work in EmitCatchGroup(
                code,
                method,
                group,
                context,
                exceptionMetadata,
                region,
                loopBreakDepth,
                loopContinueDepth,
                dispatcherContinueDepth,
                enclosingLeaveDepth))
            {
                yield return work;
            }
            yield break;
        }
        if (group.Clauses.Length == 1)
        {
            foreach (var work in EmitCleanupGroup(
                code,
                method,
                group,
                context,
                exceptionMetadata,
                region,
                loopBreakDepth,
                loopContinueDepth,
                dispatcherContinueDepth,
                enclosingLeaveDepth))
            {
                yield return work;
            }
            yield break;
        }
        throw UnsupportedExceptionShape(
            method,
            "an exception group must contain typed catches or one finally clause");
    }

    private IEnumerable<ExceptionRegionWork> EmitCatchGroup(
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
        frames.Emit(code, ExceptionFrameStep.Enter, method, group, context, exceptionMetadata);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Block,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        exceptions.Emit(code);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.TryTable,
            WasmInstructionOperand.TryTableCatch(
                WasmOpcodes.EmptyBlockType,
                0,
                0)));
        foreach (var work in protectedParts.Emit(code, method, group, context, exceptionMetadata))
        {
            yield return work;
        }
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        frames.Emit(code, ExceptionFrameStep.Leave, method, group, context, exceptionMetadata);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Branch,
            WasmInstructionOperand.Unsigned(1)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)context.ExceptionTemporary)));
        frames.Emit(code, ExceptionFrameStep.Unwind, method, group, context, exceptionMetadata);
        EnterExceptionCell(code, group, context);
        frames.Emit(code, ExceptionFrameStep.TargetClause, method, group, context, exceptionMetadata);
        var clauseSelector = WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            context.StackLocals,
            0,
            CliValueKind.I4,
            layouts.Target);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)clauseSelector)));
        for (var index = 0; index < group.Clauses.Length; index++)
        {
            var clause = group.Clauses[index];
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalGet,
                WasmInstructionOperand.Unsigned((uint)clauseSelector)));
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Constant,
                WasmInstructionOperand.Signed(index + 1)));
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Equal));
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.If,
                WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
            LoadExceptionRoot(code, group, context);
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalSet,
                WasmInstructionOperand.Unsigned((uint)WasmLocalLayoutPlanner.GetEvaluationStackLocal(
                    context.StackLocals,
                    0,
                    CliValueKind.ManagedReference,
                    layouts.Target))));
            frames.Emit(code, ExceptionFrameStep.EndCatch, method, group, context, exceptionMetadata);
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Block,
                WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
            yield return ExceptionRegionWork.Sequence(
                clause.HandlerBody,
                context with
                {
                    ActiveExceptionGroup = group,
                    InFinallyHandler = false,
                    BranchesToHandlerEnd = false,
                    ActiveCatchCellFrame = context.ExceptionCellFrames[group.Id],
                    ActiveCatchPassThroughToken = passThroughLocals.Find(method, group, context) is null
                        ? null
                        : context.ExceptionFrameLocals[group.Id],
                },
                null,
                null,
                0);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
            LeaveExceptionCell(code, group, context);
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Branch,
                WasmInstructionOperand.Unsigned(1)));
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        }
        LoadExceptionRoot(code, group, context);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Throw,
            WasmInstructionOperand.Unsigned(0)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        foreach (var work in continuations.Emit(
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

    private IEnumerable<ExceptionRegionWork> EmitCleanupGroup(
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
        var clause = group.Clauses[0];
        if (clause.Kind == CilExceptionRegionKind.Finally)
        {
            foreach (var work in EmitFinallyGroup(
                code,
                method,
                group,
                context,
                exceptionMetadata,
                region,
                loopBreakDepth,
                loopContinueDepth,
                dispatcherContinueDepth,
                enclosingLeaveDepth))
            {
                yield return work;
            }
            yield break;
        }
        frames.Emit(code, ExceptionFrameStep.Enter, method, group, context, exceptionMetadata);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Block,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        exceptions.Emit(code);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.TryTable,
            WasmInstructionOperand.TryTableCatch(
                WasmOpcodes.EmptyBlockType,
                0,
                0)));
        foreach (var work in protectedParts.Emit(code, method, group, context, exceptionMetadata))
        {
            yield return work;
        }
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        frames.Emit(code, ExceptionFrameStep.Leave, method, group, context, exceptionMetadata);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Branch,
            WasmInstructionOperand.Unsigned(1)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)context.ExceptionTemporary)));
        frames.Emit(code, ExceptionFrameStep.Unwind, method, group, context, exceptionMetadata);
        EnterExceptionCell(code, group, context);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Block,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        yield return ExceptionRegionWork.Sequence(
            clause.HandlerBody,
            context with { ActiveExceptionGroup = group, InFinallyHandler = false, BranchesToHandlerEnd = false },
            null,
            null,
            0);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        LoadExceptionRoot(code, group, context);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Throw,
            WasmInstructionOperand.Unsigned(0)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        foreach (var work in continuations.Emit(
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

    private IEnumerable<ExceptionRegionWork> EmitFinallyGroup(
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
        var clause = group.Clauses[0];
        // The normal path has no exception cell; the landing pad enters one.
        EmitAddressConstant(code, 0);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)context.ExceptionCellFrames[group.Id])));
        frames.Emit(code, ExceptionFrameStep.Enter, method, group, context, exceptionMetadata);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Block,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        exceptions.Emit(code);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.TryTable,
            WasmInstructionOperand.TryTableCatch(
                WasmOpcodes.EmptyBlockType,
                0,
                0)));
        foreach (var work in protectedParts.Emit(code, method, group, context, exceptionMetadata))
        {
            yield return work;
        }
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        frames.Emit(code, ExceptionFrameStep.Leave, method, group, context, exceptionMetadata);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Branch,
            WasmInstructionOperand.Unsigned(1)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)context.ExceptionTemporary)));
        frames.Emit(code, ExceptionFrameStep.Unwind, method, group, context, exceptionMetadata);
        EnterExceptionCell(code, group, context);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));

        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Block,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        // The protected body's leave already selected a normal continuation.
        // Run the entire finally before dispatching that saved destination;
        // testing its selector between handler regions would truncate cleanup.
        yield return ExceptionRegionWork.Sequence(
            clause.HandlerBody,
            context with { ActiveExceptionGroup = group, InFinallyHandler = true, BranchesToHandlerEnd = false },
            null,
            null,
            0);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));

        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)context.ExceptionCellFrames[group.Id])));
        if (layouts.Target.UsesMemory64)
        {
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I64EqualZero));
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        }
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.If,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        LoadExceptionRoot(code, group, context);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Throw,
            WasmInstructionOperand.Unsigned(0)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));

        foreach (var work in continuations.Emit(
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

    private void EmitAddressConstant(IWasmInstructionWriter code, int value)
    {
        if (layouts.Target.UsesMemory64)
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I64Constant,
                WasmInstructionOperand.Signed64(value)));
        }
        else
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.I32Constant,
                WasmInstructionOperand.Signed(value)));
        }
    }

    // At a landing pad, after the frame arenas were rewound: a one-slot root frame of the block's own holds the exception
    // in flight while its handler runs. Nothing between the catch and here collects. The runtime enters it out of line,
    // so the pad stays one call where an inlined frame entry would grow the method around its normal path.
    private void EnterExceptionCell(
        IWasmInstructionWriter code,
        StructuredExceptionGroup group,
        MethodEmissionContext context)
    {
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)context.ExceptionTemporary)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
            RuntimeImportSymbol.ExceptionCellEnter, context.RuntimeImportSelection))));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)context.ExceptionCellFrames[group.Id])));
    }

    private void LoadExceptionRoot(
        IWasmInstructionWriter code,
        StructuredExceptionGroup group,
        MethodEmissionContext context)
    {
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)context.ExceptionCellFrames[group.Id])));
        ManagedMemoryEmitter.EmitLoadBySize(code, layouts.Target, 0, layouts.Target.ObjectReferenceSize);
    }

    // A catch handler that ends normally leaves its exception cell, the newest root frame: the handler's own calls
    // left theirs.
    private void LeaveExceptionCell(
        IWasmInstructionWriter code,
        StructuredExceptionGroup group,
        MethodEmissionContext context)
    {
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)context.ExceptionCellFrames[group.Id])));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)runtimeImports.Resolve(
            RuntimeImportSymbol.ExceptionCellLeave, context.RuntimeImportSelection))));
    }

    private static CompilerException UnsupportedExceptionShape(
        StructuredMethod method,
        string message) => new(new CompilerDiagnostic(
            DiagnosticCode.UnsupportedCil,
            message,
            method.Header.Method.Name));
}
