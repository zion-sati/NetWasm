// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;

internal sealed class StructFieldMethodCallEmitter(ITargetLayout layouts) : IStructFieldMethodCallEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public void Emit(IWasmInstructionWriter code, IFunctionIndexResolver functionIndices, MethodInstanceModel method,
        ReadOnlySpan<StructFieldAddress> fields)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(functionIndices);
        ArgumentNullException.ThrowIfNull(method);
        foreach (var field in fields)
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)field.Local)));
            if (field.Offset == 0) continue;
            ManagedMemoryEmitter.EmitAddressConstant(code, _layouts.Target, field.Offset);
            ManagedMemoryEmitter.EmitAddressAdd(code, _layouts.Target);
        }
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)functionIndices.Resolve(method))));
    }
}
