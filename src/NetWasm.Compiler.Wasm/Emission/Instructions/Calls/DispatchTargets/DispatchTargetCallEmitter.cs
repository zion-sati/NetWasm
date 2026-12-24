// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal sealed class DispatchTargetCallEmitter(
    ITargetLayout layouts,
    IValueLayoutProvider values,
    IAddressInstructionEmitter addresses,
    IValueFrameAddressEmitter frameAddresses,
    IValueTypeArgumentConventionFactory argumentConventions,
    IValueTypeResultConventionFactory resultConventions) : IDispatchTargetCallEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IValueFrameAddressEmitter _frameAddresses = frameAddresses ?? throw new ArgumentNullException(nameof(frameAddresses));
    private readonly IValueTypeArgumentConventionFactory _argumentConventions =
        argumentConventions ?? throw new ArgumentNullException(nameof(argumentConventions));
    private readonly IValueTypeResultConventionFactory _resultConventions =
        resultConventions ?? throw new ArgumentNullException(nameof(resultConventions));

    public void Emit(DispatchCall call, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(functionIndices);
        var instruction = call.Request.Instruction;
        var context = instruction.Context;
        if (call.ReturnsValue)
        {
            // The target's own signature decides how it returns a value type, as its function type does.
            _resultConventions.Create(target.Method.Signature.ReturnSignatureType).Emit(code,
                writer => _frameAddresses.Emit(writer, context, call.ReturnOffset),
                new(context.StructResultLocals, context.VectorScratch, context.CallResultLanes.Calls.ContainsKey(instruction.Instruction.Offset)),
                writer => EmitCall(call, target, writer, functionIndices));
            return;
        }
        EmitCall(call, target, code, functionIndices);
        var returnType = call.Request.Method.Signature.ReturnType;
        if (returnType != CliValueKind.Void)
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet,
                WasmInstructionOperand.Unsigned((uint)StackLocal(context, call.Request.ArgumentBase, returnType))));
        }
    }

    private void EmitCall(DispatchCall call, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
    {
        var instruction = call.Request.Instruction;
        var context = instruction.Context;
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)call.ReceiverLocal)));
        if (target.ReceiverType.IsValueType && target.Method.DeclaringType.IsValueType)
        {
            // A value type's own method takes the address of the boxed value's payload.
            _addresses.Emit(code, WasmTargetLayout.Align(
                _layouts.Target.ObjectHeaderSize,
                _values.GetValueLayout(target.ReceiverType).Alignment));
            _addresses.Emit(code, AddressOperation.Add);
        }
        // A static target (an array's interface methods in SZArrayHelper) takes the receiver as its first parameter.
        for (var index = 1; index < call.Request.Consumed; index++)
        {
            var slot = call.Request.ArgumentBase + index;
            var local = StackLocal(context, slot, instruction.Stack[slot]);
            _argumentConventions.Create(StructParameters.Parameter(target.Method.Signature, target.Method.Definition.IsStatic, index))
                .Emit(code, writer => writer.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)local))),
                    new(context, instruction.Instruction.Offset, index, context.VectorScratch));
        }
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)functionIndices.Resolve(target.Method))) with
        {
            CallSite = instruction.Instruction.CallSite,
        });
    }

    private int StackLocal(MethodEmissionContext context, int slot, CliValueKind type) =>
        WasmLocalLayoutPlanner.GetEvaluationStackLocal(context.StackLocals, slot, type, _layouts.Target);
}
