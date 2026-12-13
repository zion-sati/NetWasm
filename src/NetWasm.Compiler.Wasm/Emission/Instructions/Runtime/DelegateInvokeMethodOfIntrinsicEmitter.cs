// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

// DelegateMetadata.InvokeMethodOf(target): the MethodInfo of the Invoke of the delegate's own type, for DynamicInvoke on
// a value typed Delegate. The delegate's type id is searched among the delegate types whose Invoke the DynamicInvoke
// plan runs, and each case yields that Invoke's descriptor, which DynamicInvoke's own search then takes. Reaching
// InvokeMethodOf gave every allocated delegate type's Invoke a descriptor (DelegateMetadataReachability); a type whose
// Invoke the plan does not run, as one with a by-reference parameter, yields null.
internal sealed class DelegateInvokeMethodOfIntrinsicEmitter(
    ITargetLayout layouts,
    ITypeLayoutProvider types,
    IMemberDescriptorLayout descriptors,
    IKeyedDispatchEmitter keyedDispatch) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(code);
        var target = request.Local(0, CliValueKind.ManagedReference);
        var typeId = request.Instruction.Context.NumericTemporaryI4;
        var invokes = request.Instruction.Target.MemberExecution.DelegateInvocation?.Methods.Values
            .OrderBy(method => method.CanonicalName, StringComparer.Ordinal)
            .Select(method => (Key: (long)types.GetObjectLayout(method.DeclaringType).TypeId, Method: method))
            .ToArray() ?? [];
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)target)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, 0)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)typeId)));
        keyedDispatch.Emit(code, KeyedDispatch.Of(
            typeId,
            wide: false,
            invokes.Select(invoke => (invoke.Key, (Action)(() =>
                WriteResult(code, target, descriptors.GetDescriptorAddress(invoke.Method))))),
            () => WriteResult(code, target, 0)));
    }

    private void WriteResult(IWasmInstructionWriter code, int result, int address)
    {
        code.Write(layouts.Target.UsesMemory64
            ? WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(address))
            : WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(address)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)result)));
    }
}
