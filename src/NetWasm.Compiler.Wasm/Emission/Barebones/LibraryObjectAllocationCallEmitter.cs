// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

internal sealed class LibraryObjectAllocationCallEmitter(IAddressInstructionEmitter addresses) : IObjectAllocationCallEmitter
{
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public void Emit(IWasmInstructionWriter code, ObjectAllocationPolicy policy, ObjectLayout layout)
    {
        ArgumentNullException.ThrowIfNull(code);
        _addresses.Emit(code, layout.Size);
        code.Write(WasmInstruction.Constant(layout.TypeId, wide: false));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)policy.Library.Object.Value)));
    }
}
