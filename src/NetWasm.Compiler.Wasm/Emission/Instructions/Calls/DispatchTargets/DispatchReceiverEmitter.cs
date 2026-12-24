// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal sealed class DispatchReceiverEmitter(
    ITargetLayout layouts,
    IConstrainedReferenceReceiverEmitter constrainedReceivers,
    IAddressInstructionEmitter addresses,
    IConditionalExceptionEmitter throws,
    IReceiverNullProver receivers) : IDispatchReceiverEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IConstrainedReferenceReceiverEmitter _constrainedReceivers =
        constrainedReceivers ?? throw new ArgumentNullException(nameof(constrainedReceivers));
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IConditionalExceptionEmitter _throws = throws ?? throw new ArgumentNullException(nameof(throws));
    private readonly IReceiverNullProver _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));

    public int Emit(CallEmissionRequest request, IWasmInstructionWriter code)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        var instruction = request.Instruction;
        var receiver = _constrainedReceivers.Emit(instruction, code, request.ArgumentBase, request.ConstrainedType) ??
            WasmLocalLayoutPlanner.GetEvaluationStackLocal(
                instruction.Context.StackLocals, request.ArgumentBase, CliValueKind.ManagedReference, _layouts.Target);
        if (!_receivers.Proves(instruction))
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)receiver)));
            _addresses.Emit(code, AddressOperation.EqualZero);
            _throws.Emit(code, ManagedExceptionKind.NullReference, instruction.Context.ManagedThrowFunction);
        }
        return receiver;
    }
}
