// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class NormalContinuationEmitter : INormalContinuationEmitter
{
    public IEnumerable<ExceptionRegionWork> Emit(
        IWasmInstructionWriter code,
        StructuredExceptionGroup group,
        MethodEmissionContext context,
        StructuredExceptionRegion region,
        int? loopBreakDepth,
        int? loopContinueDepth,
        int? dispatcherContinueDepth,
        int? enclosingLeaveDepth)
    {
        var selector = context.ExceptionContinuationLocals[group.Id];
        if (group.ContinuationDispatcher is { } dispatcher)
        {
            var defaultIndex = region.FallthroughContinuation?.Value ?? 0;
            SetDispatcherTarget(group.NormalContinuations[defaultIndex]);
            for (var index = 0; index < group.NormalContinuations.Length; index++)
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.LocalGet,
                    WasmInstructionOperand.Unsigned((uint)selector)));
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.I32Constant,
                    WasmInstructionOperand.Signed(index + 1)));
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Equal));
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.If,
                    WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
                SetDispatcherTarget(group.NormalContinuations[index]);
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
            }
            yield break;

            void SetDispatcherTarget(StructuredExceptionContinuation continuation)
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.I32Constant,
                    WasmInstructionOperand.Signed(continuation.Target.Value)));
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.LocalSet,
                    WasmInstructionOperand.Unsigned((uint)context.DispatcherProgramCounter)));
            }
        }
        for (var index = 0; index < group.NormalContinuations.Length; index++)
        {
            if (index == region.FallthroughContinuation?.Value)
            {
                continue;
            }
            var continuationId = new StructuredContinuationId(index);
            EmitContinuationSelected(
                code,
                selector,
                index,
                region.DispatcherContinuations.Contains(continuationId) &&
                index == 0);
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.If,
                WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
            var continuation = group.NormalContinuations[index];
            if (region.DispatcherContinuations.Contains(continuationId))
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.I32Constant,
                    WasmInstructionOperand.Signed(continuation.Target.Value)));
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.LocalSet,
                    WasmInstructionOperand.Unsigned(
                        (uint)context.DispatcherProgramCounter)));
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.Branch,
                    WasmInstructionOperand.Unsigned((uint)(
                        (dispatcherContinueDepth ?? throw new InvalidOperationException(
                            "an exception continuation routed through a dispatcher " +
                            "was emitted outside that dispatcher")) + 1))));
            }
            else if (context.ActiveExceptionGroup is { } parent &&
                TryGetContinuationIndex(parent, continuation.Target, out var parentIndex))
            {
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.I32Constant,
                    WasmInstructionOperand.Signed(parentIndex + 1)));
                code.Write(WasmInstruction.WithOperand(
                    WasmOpcodes.LocalSet,
                    WasmInstructionOperand.Unsigned((uint)context.ExceptionContinuationLocals[parent.Id])));
            }
            else
            {
                // A leave to an enclosing group's continuation ends this body as it
                // would end the enclosing protected code.
                yield return ExceptionRegionWork.Continuation(
                    continuation.Body,
                    context with { BranchesToHandlerEnd = true },
                    depth: 1,
                    loopBreakDepth,
                    loopContinueDepth,
                    enclosingLeaveDepth);
            }
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        }
    }

    private static void EmitContinuationSelected(
        IWasmInstructionWriter code,
        int selector,
        int continuationIndex,
        bool includeDefault)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)selector)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Constant,
            WasmInstructionOperand.Signed(continuationIndex + 1)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Equal));
        if (!includeDefault)
        {
            return;
        }
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)selector)));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32EqualZero));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Or));
    }

    private static bool TryGetContinuationIndex(
        StructuredExceptionGroup group,
        StructuredBlockId target,
        out int index)
    {
        for (index = 0; index < group.NormalContinuations.Length; index++)
        {
            if (group.NormalContinuations[index].Target == target)
            {
                return true;
            }
        }
        index = -1;
        return false;
    }
}
