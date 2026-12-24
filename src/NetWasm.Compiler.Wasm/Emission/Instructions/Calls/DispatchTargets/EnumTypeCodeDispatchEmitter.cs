// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal sealed class EnumTypeCodeDispatchEmitter(
    ITargetLayout layouts, IEnumTypeCodeEmitter emitter, IEnumValueReturnEmitter valueReturns) : IDispatchIntrinsicEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IEnumTypeCodeEmitter _emitter = emitter ?? throw new ArgumentNullException(nameof(emitter));
    private readonly IEnumValueReturnEmitter _valueReturns = valueReturns ?? throw new ArgumentNullException(nameof(valueReturns));

    public void Emit(CallEmissionRequest request, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(target);
        var intrinsic = new RuntimeIntrinsicEmissionRequest(
            new(request.Instruction, target.Method, request.ArgumentBase, request.Consumed),
            RuntimeIntrinsic.EnumGetTypeCode, null, _layouts.Target, functionIndices);
        var context = request.Instruction.Context;
        // TypeCode itself is returned through the value frame; an integer result goes straight to its stack local.
        var returnsValue = target.Method.Signature.ReturnType == CliValueKind.ValueType;
        var result = returnsValue ? context.NumericTemporaryI4 : intrinsic.Local(0, CliValueKind.I4);
        _emitter.EmitTypeCode(
            code, intrinsic.Local(0, CliValueKind.ManagedReference), result, context.NumericTemporaryI4, context.ManagedThrowFunction);
        if (returnsValue)
            _valueReturns.Emit(code, intrinsic, result);
    }
}
