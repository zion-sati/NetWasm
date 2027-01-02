// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// A catch takes the program's own exceptions, each of which carries its object. A clean-up runs for the host's too, and passes on the very
// exception it stopped, whose reference stays on the operand stack below the clean-up's code.
internal sealed class BarebonesThrownRegionEmitter(
    ITargetLayout layouts,
    IExceptionPayloadBlockEmitter payloads,
    ILandingPadRestoreEmitter restores,
    IProtectedPartsEmitter protectedParts,
    INormalContinuationEmitter continuations,
    IHandlerThrowClassifier handlers) : IThrownRegionEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IExceptionPayloadBlockEmitter _payloads = payloads ?? throw new ArgumentNullException(nameof(payloads));
    private readonly ILandingPadRestoreEmitter _restores = restores ?? throw new ArgumentNullException(nameof(restores));
    private readonly IProtectedPartsEmitter _protectedParts = protectedParts ?? throw new ArgumentNullException(nameof(protectedParts));
    private readonly INormalContinuationEmitter _continuations = continuations ?? throw new ArgumentNullException(nameof(continuations));
    private readonly IHandlerThrowClassifier _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));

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
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(context);
        var regions = group.Clauses switch
        {
            [{ Kind: CilExceptionRegionKind.Catch } clause] => EmitCatch(code, method, group, clause, context, exceptionMetadata),
            [{ Kind: CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault } clause] =>
                EmitCleanup(code, method, group, clause, context, exceptionMetadata),
            _ => throw new InvalidOperationException($"A try of '{method.Header.Method.Name}' has more than one handler."),
        };
        return Follow(regions, _continuations.Emit(
            code, group, context, region, loopBreakDepth, loopContinueDepth, dispatcherContinueDepth, enclosingLeaveDepth));
    }

    private static IEnumerable<ExceptionRegionWork> Follow(IEnumerable<ExceptionRegionWork> regions, IEnumerable<ExceptionRegionWork> continuations)
    {
        foreach (var work in regions) yield return work;
        foreach (var work in continuations) yield return work;
    }

    private IEnumerable<ExceptionRegionWork> EmitCatch(IWasmInstructionWriter code, StructuredMethod method, StructuredExceptionGroup group,
        StructuredExceptionClause clause, MethodEmissionContext context, IEntryLookup<StructuredExceptionGroupKey, ExceptionGroupMetadata> metadata)
    {
        _restores.Emit(code, LandingPadRestoreStep.BlockEntry, context, group.Id);
        Block(code, WasmOpcodes.EmptyBlockType);
        _payloads.Emit(code);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.TryTable, WasmInstructionOperand.TryTableCatch(WasmOpcodes.EmptyBlockType, 0, 0)));
        foreach (var work in _protectedParts.Emit(code, method, group, context, metadata)) yield return work;
        End(code);
        Local(code, WasmOpcodes.Branch, 1);
        End(code);
        Local(code, WasmOpcodes.LocalSet, WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            context.StackLocals, 0, CliValueKind.ManagedReference, _layouts.Target));
        _restores.Emit(code, LandingPadRestoreStep.Pad, context, group.Id);
        Block(code, WasmOpcodes.EmptyBlockType);
        yield return Handler(group, clause, context);
        End(code);
        End(code);
    }

    private IEnumerable<ExceptionRegionWork> EmitCleanup(IWasmInstructionWriter code, StructuredMethod method, StructuredExceptionGroup group,
        StructuredExceptionClause clause, MethodEmissionContext context, IEntryLookup<StructuredExceptionGroupKey, ExceptionGroupMetadata> metadata)
    {
        // A finally runs for the protected code's own end too, with no exception below it.
        var both = clause.Kind == CilExceptionRegionKind.Finally;
        // An exception that leaves the clean-up replaces the one it stopped, whose object is then needed. The host's have none, and only
        // they are left in a module whose throws never run.
        var replaces = context.ThrownExceptionRelease.IsPresent && _handlers.Classify(method, clause);
        var stopped = context.ExceptionFrameLocals[group.Id];
        var thrown = context.ExceptionCellFrames[group.Id];
        if (both) Set(code, stopped, 0);
        if (replaces)
        {
            Null(code);
            Local(code, WasmOpcodes.LocalSet, thrown);
        }
        _restores.Emit(code, LandingPadRestoreStep.BlockEntry, context, group.Id);
        Block(code, both ? ExceptionReference : WasmOpcodes.EmptyBlockType);
        if (both) Block(code, ExceptionReference);
        Block(code, ExceptionReference);
        if (replaces)
        {
            _payloads.Emit(code);
            TryForAny(code, 1);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.TryTable, WasmInstructionOperand.TryTableCatch(WasmOpcodes.EmptyBlockType, 0, 1)));
        }
        else
        {
            TryForAny(code, 0);
        }
        foreach (var work in _protectedParts.Emit(code, method, group, context, metadata)) yield return work;
        End(code);
        if (replaces) End(code);
        if (both) NoException(code);
        Local(code, WasmOpcodes.Branch, replaces ? 2 : 1);
        End(code);
        if (replaces)
        {
            Local(code, WasmOpcodes.LocalSet, thrown);
            NoException(code);
            End(code);
        }
        _restores.Emit(code, LandingPadRestoreStep.Pad, context, group.Id);
        if (both)
        {
            Set(code, stopped, 1);
            End(code);
        }
        if (replaces)
        {
            Block(code, WasmOpcodes.EmptyBlockType);
            Block(code, ExceptionReference);
            TryForAny(code, 0);
        }
        Block(code, WasmOpcodes.EmptyBlockType);
        yield return Handler(group, clause, context);
        End(code);
        if (replaces)
        {
            End(code);
            Local(code, WasmOpcodes.Branch, 1);
            End(code);
            Local(code, WasmOpcodes.LocalGet, thrown);
            Local(code, WasmOpcodes.Call, context.ThrownExceptionRelease.Value);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.ThrowRef));
            End(code);
        }
        if (both)
        {
            Local(code, WasmOpcodes.LocalGet, stopped);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
            Local(code, WasmOpcodes.BranchIf, 0);
        }
        if (replaces)
        {
            Local(code, WasmOpcodes.LocalGet, thrown);
            IsPresent(code);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
            Local(code, WasmOpcodes.LocalGet, thrown);
            Local(code, WasmOpcodes.Throw, 0);
            End(code);
        }
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.ThrowRef));
        End(code);
        if (both) code.Write(WasmInstruction.NoOperand(WasmOpcodes.Drop));
    }

    private const byte ExceptionReference = (byte)WasmValueType.ExnRef;

    private static ExceptionRegionWork Handler(StructuredExceptionGroup group, StructuredExceptionClause clause, MethodEmissionContext context) =>
        ExceptionRegionWork.Sequence(
            clause.HandlerBody,
            context with
            {
                ActiveExceptionGroup = group,
                InFinallyHandler = clause.Kind == CilExceptionRegionKind.Finally,
                BranchesToHandlerEnd = false,
            },
            null,
            null,
            0);

    private static void Block(IWasmInstructionWriter code, byte type) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Block, WasmInstructionOperand.BlockType(type)));

    private static void TryForAny(IWasmInstructionWriter code, uint label) => code.Write(
        WasmInstruction.WithOperand(WasmOpcodes.TryTable, WasmInstructionOperand.TryTableCatchAllRef(WasmOpcodes.EmptyBlockType, label)));

    private static void NoException(IWasmInstructionWriter code) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.ReferenceNull, WasmInstructionOperand.BlockType(ExceptionReference)));

    private static void End(IWasmInstructionWriter code) => code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));

    private static void Local(IWasmInstructionWriter code, byte operation, int index) =>
        code.Write(WasmInstruction.WithOperand(operation, WasmInstructionOperand.Unsigned((uint)index)));

    private static void Set(IWasmInstructionWriter code, int local, int value)
    {
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(value)));
        Local(code, WasmOpcodes.LocalSet, local);
    }

    private void Null(IWasmInstructionWriter code) => code.Write(_layouts.Target.UsesMemory64
        ? WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(0))
        : WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(0)));

    private void IsPresent(IWasmInstructionWriter code)
    {
        if (!_layouts.Target.UsesMemory64) return;
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I64EqualZero));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
    }
}
