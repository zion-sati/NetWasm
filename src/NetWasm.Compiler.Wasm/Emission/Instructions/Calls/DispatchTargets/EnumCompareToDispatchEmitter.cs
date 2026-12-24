// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal sealed class EnumCompareToDispatchEmitter(ITargetLayout layouts, IEnumCompareToEmitter emitter) : IDispatchIntrinsicEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IEnumCompareToEmitter _emitter = emitter ?? throw new ArgumentNullException(nameof(emitter));

    public void Emit(CallEmissionRequest request, DispatchTargetModel target, IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(request);
        var context = request.Instruction.Context;
        int Local(int slot, CliValueKind type) => WasmLocalLayoutPlanner.GetEvaluationStackLocal(
            context.StackLocals, request.ArgumentBase + slot, type, _layouts.Target);
        _emitter.EmitCompareTo(code, CliValueKind.ManagedReference, null,
            Local(0, CliValueKind.ManagedReference), Local(1, CliValueKind.ManagedReference), Local(0, CliValueKind.I4),
            context.ObjectTemporary, context.NumericTemporaryI4, context.ManagedThrowFunction);
    }
}
