// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.StructResults;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

// A virtual call with many targets (SharedVirtualDispatch) calls its declaration's shared dispatch function, which
// carries the one copy of the dispatch: the receiver checked for null here (and, in an audit build, against the call's
// own audited receivers, since the shared function serves every sharing call's targets), then a value-type result's
// address, the receiver and the arguments, as the targets take them.
internal sealed class SharedVirtualDispatchCallEmitter(
    ITargetLayout layouts,
    IDispatchReceiverEmitter receivers,
    IValueFrameAddressEmitter frameAddresses,
    IValueTypeArgumentConventionFactory argumentConventions,
    IValueTypeResultConventionFactory resultConventions,
    IReceiverFlowAuditEmitter audits) : ICallEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IDispatchReceiverEmitter _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly IValueFrameAddressEmitter _frameAddresses = frameAddresses ?? throw new ArgumentNullException(nameof(frameAddresses));
    private readonly IValueTypeArgumentConventionFactory _argumentConventions =
        argumentConventions ?? throw new ArgumentNullException(nameof(argumentConventions));
    private readonly IValueTypeResultConventionFactory _resultConventions =
        resultConventions ?? throw new ArgumentNullException(nameof(resultConventions));
    private readonly IReceiverFlowAuditEmitter _audits = audits ?? throw new ArgumentNullException(nameof(audits));

    public void Emit(CallEmissionRequest request, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(functionIndices);
        var instruction = request.Instruction;
        var site = instruction.Target.DispatchCallSites.Required(
            $"{instruction.Header.MethodInstance!.CanonicalName}@{instruction.Instruction.Offset:x8}");
        var shared = instruction.Target.FunctionIndices.SharedVirtualDispatches[site.Declaration.CanonicalName];
        var context = instruction.Context;
        var receiverLocal = _receivers.Emit(request, code);
        _audits.Emit(code, site, receiverLocal, context.NumericTemporaryI4, functionIndices);
        var signature = request.Method.Signature;
        var returnsValue = signature.ReturnSignatureType.StackKind == CliValueKind.ValueType;
        var lanes = context.CallResultLanes.Calls.ContainsKey(instruction.Instruction.Offset);
        var returnOffset = returnsValue && !lanes ? context.ValueLayout.TemporaryOffsets[instruction.Instruction.Offset] : 0;
        void EmitCall(IWasmInstructionWriter code)
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)receiverLocal)));
            for (var index = 1; index < request.Consumed; index++)
            {
                var local = StackLocal(context, request.ArgumentBase + index, instruction.Stack[request.ArgumentBase + index]);
                _argumentConventions.Create(StructParameters.Parameter(signature, false, index)).Emit(code,
                    writer => writer.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)local))), new(context, instruction.Instruction.Offset, index, context.VectorScratch));
            }
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)shared.Value)));
        }
        // The shared body returns as the declaration's signature does.
        if (returnsValue)
        {
            _resultConventions.Create(signature.ReturnSignatureType).Emit(code,
                writer => _frameAddresses.Emit(writer, context, returnOffset), new(context.StructResultLocals, context.VectorScratch, lanes),
                EmitCall);
        }
        else
        {
            EmitCall(code);
        }
        instruction.Stack.RemoveRange(request.ArgumentBase, request.Consumed);
        if (returnsValue && lanes)
        {
            // The results stay in the shape's lanes.
            instruction.Stack.Add(CliValueKind.ValueType);
            return;
        }
        if (returnsValue)
        {
            _frameAddresses.Emit(code, context, returnOffset);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)StackLocal(
                context, request.ArgumentBase, CliValueKind.ValueType))));
            instruction.Stack.Add(CliValueKind.ValueType);
        }
        else if (signature.ReturnType != CliValueKind.Void)
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)StackLocal(
                context, request.ArgumentBase, signature.ReturnType))));
            instruction.Stack.Add(signature.ReturnType);
        }
    }

    private int StackLocal(MethodEmissionContext context, int slot, CliValueKind type) =>
        WasmLocalLayoutPlanner.GetEvaluationStackLocal(context.StackLocals, slot, type, _layouts.Target);
}
