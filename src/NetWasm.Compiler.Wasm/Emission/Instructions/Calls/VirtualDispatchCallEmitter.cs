// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

// A call that dispatches on its receiver: the receiver checked, then its one target run, or the target its type picks,
// then the result put on the evaluation stack.
internal sealed class VirtualDispatchCallEmitter(
    ITargetLayout layouts,
    IDispatchCallSiteReader sites,
    IVirtualDispatchEmissionPlanBuilder plans,
    IVirtualDispatchCasePlanner cases,
    IVirtualDispatchCaseSharing caseSharing,
    IDispatchReceiverEmitter receivers,
    IReceiverFlowAuditEmitter audits,
    IDispatchTargetEmitter targets,
    IReceiverTypeDispatchEmitter typeDispatch,
    IValueFrameAddressEmitter frameAddresses) :
    ICallEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IDispatchCallSiteReader _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IVirtualDispatchEmissionPlanBuilder _plans = plans ?? throw new ArgumentNullException(nameof(plans));
    private readonly IVirtualDispatchCasePlanner _cases = cases ?? throw new ArgumentNullException(nameof(cases));
    private readonly IVirtualDispatchCaseSharing _caseSharing = caseSharing ?? throw new ArgumentNullException(nameof(caseSharing));
    private readonly IDispatchReceiverEmitter _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));
    private readonly IReceiverFlowAuditEmitter _audits = audits ?? throw new ArgumentNullException(nameof(audits));
    private readonly IDispatchTargetEmitter _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IReceiverTypeDispatchEmitter _typeDispatch = typeDispatch ?? throw new ArgumentNullException(nameof(typeDispatch));
    private readonly IValueFrameAddressEmitter _frameAddresses = frameAddresses ?? throw new ArgumentNullException(nameof(frameAddresses));

    public void Emit(CallEmissionRequest request, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(functionIndices);
        var instruction = request.Instruction;
        var context = instruction.Context;
        var signature = request.Method.Signature;
        var dispatch = _sites.Read(instruction);
        var plan = _plans.Build(request.Method, dispatch.Targets, exhaustive: !dispatch.PreciseTargets);
        var dispatchCases = _cases.Plan(plan.CheckedTargets, dispatch.Targets, exhaustive: !dispatch.PreciseTargets);
        var receiver = _receivers.Emit(request, code);
        _audits.Emit(code, dispatch, receiver, context.NumericTemporaryI4, functionIndices);
        var returnsValue = signature.ReturnSignatureType.StackKind == CliValueKind.ValueType;
        var lanes = context.CallResultLanes.Calls.ContainsKey(instruction.Instruction.Offset);
        var call = new DispatchCall(request, receiver, returnsValue,
            returnsValue && !lanes ? context.ValueLayout.TemporaryOffsets[instruction.Instruction.Offset] : 0);
        // Receivers the flow found all run one method (RunsOneMethod), or the method is final and every receiver runs
        // it: with one code, the call runs it, the receiver checked for null only (and, in an audit build, against
        // the flow's receivers above).
        if ((dispatch.RunsOneMethod || request.Method.Definition.IsFinal) && _caseSharing.SharesOneCase(dispatch.Targets))
            _targets.Emit(call, dispatch.Targets[0], code, functionIndices);
        else
            _typeDispatch.Emit(call, dispatchCases, plan.FallbackTarget, code, functionIndices);
        instruction.Stack.RemoveRange(request.ArgumentBase, request.Consumed);
        if (returnsValue && !lanes)
        {
            _frameAddresses.Emit(code, context, call.ReturnOffset);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)
                WasmLocalLayoutPlanner.GetEvaluationStackLocal(
                    context.StackLocals, request.ArgumentBase, CliValueKind.ValueType, _layouts.Target))));
        }
        // Every target left its result in the stack local, or a value type's in the shape's lanes.
        if (signature.ReturnType != CliValueKind.Void)
            instruction.Stack.Add(signature.ReturnType);
    }
}
