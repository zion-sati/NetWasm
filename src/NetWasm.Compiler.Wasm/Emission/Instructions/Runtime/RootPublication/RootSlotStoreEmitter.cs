// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;

internal sealed class RootSlotStoreEmitter(ITargetLayout layouts, IRootValueEmitter values) : IRootSlotStoreEmitter
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IRootValueEmitter _values = values ?? throw new ArgumentNullException(nameof(values));

    public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, int slot, RootSource? source)
    {
        // The frame is a live allocation, so the slot offset cannot wrap and
        // the store carries it instead of an address addition.
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)request.Context.RootFrame)));
        _values.Emit(request, code, source);
        ManagedMemoryEmitter.EmitStoreBySize(
            code,
            _layouts.Target,
            checked(slot * _layouts.Target.ObjectReferenceSize),
            _layouts.Target.ObjectReferenceSize);
    }
}
