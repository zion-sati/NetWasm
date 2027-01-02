// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.MemberExecution;

internal sealed class MemberArgumentSlotEmitter(
    ITargetLayout layouts,
    IRuntimeObjectLayout objects,
    IAddressInstructionEmitter addresses) : IMemberArgumentSlotEmitter
{
    private readonly ITargetLayout _layouts = layouts ??
        throw new ArgumentNullException(nameof(layouts));
    private readonly IRuntimeObjectLayout _objects = objects ??
        throw new ArgumentNullException(nameof(objects));
    private readonly IAddressInstructionEmitter _addresses = addresses ??
        throw new ArgumentNullException(nameof(addresses));

    public void Emit(IWasmInstructionWriter code, int argumentsLocal, int index)
    {
        ArgumentNullException.ThrowIfNull(code);
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)argumentsLocal)));
        ManagedMemoryEmitter.EmitReferenceLoad(
            code,
            _layouts.Target,
            _objects.ArrayDataPointerOffset);
        if (index != 0)
        {
            _addresses.Emit(code, checked(index * _layouts.Target.ObjectReferenceSize));
            _addresses.Emit(code, AddressOperation.Add);
        }
    }
}
