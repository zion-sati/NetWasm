// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Delegates;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DelegateAdapter;

internal sealed class DelegateAdapterFieldsEmitter(
    ITargetLayout layouts,
    IRuntimeObjectLayout objects) : IDelegateAdapterFieldsEmitter
{
    private readonly ITargetLayout _layouts = layouts ??
        throw new ArgumentNullException(nameof(layouts));
    private readonly IRuntimeObjectLayout _objects = objects ??
        throw new ArgumentNullException(nameof(objects));

    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, ObjectArrayDelegateAdapterPlan plan)
    {
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned(
                (uint)request.Instruction.Context.ObjectTemporary)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned(
                (uint)request.Local(0, CliValueKind.ManagedReference))));
        ManagedMemoryEmitter.EmitStoreBySize(
            code,
            _layouts.Target,
            _objects.DelegateTargetOffset,
            _layouts.Target.ObjectReferenceSize);

        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned(
                (uint)request.Instruction.Context.ObjectTemporary)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Constant,
            WasmInstructionOperand.Signed(
                request.FunctionIndices.Resolve(plan.Target))));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Store,
            WasmInstructionOperand.Memory(
                2,
                (uint)_objects.DelegateMethodIdOffset)));

        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned(
                (uint)request.Instruction.Context.ObjectTemporary)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalSet,
            WasmInstructionOperand.Unsigned(
                (uint)request.Local(0, CliValueKind.ManagedReference))));
    }
}
