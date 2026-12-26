// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal sealed class ReceiverTypeDispatchEmitter(
    IKeyedDispatchEmitter keyedDispatch,
    IDispatchTargetEmitter targets,
    IImplicitExceptionEmitter exceptions) : IReceiverTypeDispatchEmitter
{
    private readonly IKeyedDispatchEmitter _keyedDispatch = keyedDispatch ?? throw new ArgumentNullException(nameof(keyedDispatch));
    private readonly IDispatchTargetEmitter _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IImplicitExceptionEmitter _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));

    public void Emit(DispatchCall call, ImmutableArray<VirtualDispatchCase> cases, DispatchTargetModel? fallback,
        IWasmInstructionWriter code, IFunctionIndexResolver functionIndices)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(code);
        var context = call.Request.Instruction.Context;
        void EmitFallback()
        {
            if (fallback is null)
                _exceptions.Emit(code, ManagedExceptionKind.DispatchMiss, context.ManagedThrowFunction);
            else
                _targets.Emit(call, fallback, code, functionIndices);
        }
        if (cases.IsEmpty)
        {
            EmitFallback();
            return;
        }

        var typeIdLocal = context.NumericTemporaryI4;
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)call.ReceiverLocal)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, 0)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)typeIdLocal)));
        _keyedDispatch.Emit(code, new KeyedDispatch(
            typeIdLocal,
            wide: false,
            [.. cases.Select(dispatchCase => new KeyRange(dispatchCase.LowTypeId, dispatchCase.HighTypeId))],
            index => _targets.Emit(call, cases[index].Target, code, functionIndices),
            EmitFallback));
    }
}
