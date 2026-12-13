// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Encoding;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

// DelegateMetadata.MethodOf(methodId): the MethodInfo of the method a delegate's method ID names. The ID is the
// function index ldftn or ldvirtftn loaded, so the callable methods' function indices are searched, as a calli
// searches them, and each case yields its method's descriptor, the static object an ldtoken of it names. Reaching
// MethodOf gave every callable method a descriptor (MemberReachabilityExpander). An index no callable method has,
// as a delegate the runtime made over a function of its own has, yields null. A delegate type's Invoke methods
// share their type's invoke function; the first by canonical name answers for them.
internal sealed class DelegateMethodOfIntrinsicEmitter(
    ITargetLayout layouts,
    IMemberDescriptorLayout descriptors,
    IKeyedDispatchEmitter keyedDispatch) : IRuntimeIntrinsicEmitter
{
    public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code)
    {
        var methodId = request.Local(0, CliValueKind.I4);
        var result = request.Local(0, CliValueKind.ManagedReference);
        var targets = request.Instruction.Target.CallableMethods.Read().Values
            .OrderBy(method => method.CanonicalName, StringComparer.Ordinal)
            .Select(method => (Key: (long)request.FunctionIndices.Resolve(new FunctionAddress(method)), Method: method))
            .ToArray();
        keyedDispatch.Emit(code, KeyedDispatch.Of(
            methodId,
            wide: false,
            targets.Select(target => (target.Key, (Action)(() =>
                WriteResult(code, result, descriptors.GetDescriptorAddress(target.Method))))),
            () => WriteResult(code, result, 0)));
    }

    private void WriteResult(IWasmInstructionWriter code, int result, int address)
    {
        code.Write(layouts.Target.UsesMemory64
            ? WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(address))
            : WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(address)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)result)));
    }
}
