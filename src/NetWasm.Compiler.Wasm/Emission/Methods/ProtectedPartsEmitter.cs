// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class ProtectedPartsEmitter : IProtectedPartsEmitter
{
    public IEnumerable<ExceptionRegionWork> Emit(
        IWasmInstructionWriter code,
        StructuredMethod method,
        StructuredExceptionGroup group,
        MethodEmissionContext context,
        IEntryLookup<StructuredExceptionGroupKey, ExceptionGroupMetadata> exceptionMetadata)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Block,
            WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        var inside = context with
        {
            ActiveExceptionGroup = group,
            InFinallyHandler = false,
            BranchesToHandlerEnd = false,
            ProtectedBlocks = context.ProtectedBlocks.Push(new ExceptionFrameRequest(method, group, context, exceptionMetadata)),
        };
        foreach (var part in group.ProtectedParts)
        {
            switch (part)
            {
                case StructuredExceptionCode body:
                    yield return ExceptionRegionWork.Sequence(body.Body, inside, null, null, 0);
                    break;
                case StructuredNestedExceptionGroup nested:
                    yield return ExceptionRegionWork.Nested(
                        new StructuredExceptionRegion(nested.Group, null),
                        inside,
                        enclosingLeaveDepth: 0);
                    code.Write(WasmInstruction.WithOperand(
                        WasmOpcodes.LocalGet,
                        WasmInstructionOperand.Unsigned((uint)context.ExceptionContinuationLocals[group.Id])));
                    code.Write(WasmInstruction.WithOperand(
                        WasmOpcodes.BranchIf,
                        WasmInstructionOperand.Unsigned(0)));
                    break;
                default:
                    throw new InvalidOperationException(
                        $"Unknown exception part {part.GetType().Name}.");
            }
        }
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }
}
