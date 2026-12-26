// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal sealed class NullableUnboxAnyEmitter(
    ITargetLayout layouts,
    INullableFrameStoreEmitter frameStores) : INullableUnboxAnyEmitter
{
    public void Emit(
        InstructionEmissionRequest request,
        IWasmInstructionWriter code,
        CliTypeIdentity nullableType,
        CliTypeIdentity underlyingType)
    {
        var slot = request.Stack.Count - 1;
        var sourceLocal = GetStackLocal(request, slot, CliValueKind.ManagedReference);
        var targetLocal = GetStackLocal(request, slot, CliValueKind.ValueType);
        var targetOffset = request.Context.ValueLayout.TemporaryOffsets[
            request.Instruction.Offset];

        frameStores.Emit(code, request.Context, targetOffset, sourceLocal, nullableType, underlyingType);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)request.Context.ObjectTemporary)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned((uint)targetLocal)));
        request.Stack[slot] = CliValueKind.ValueType;
    }

    private int GetStackLocal(
        InstructionEmissionRequest request,
        int slot,
        CliValueKind type) => WasmLocalLayoutPlanner.GetEvaluationStackLocal(
        request.Context.StackLocals,
        slot,
        type,
        layouts.Target);
}
