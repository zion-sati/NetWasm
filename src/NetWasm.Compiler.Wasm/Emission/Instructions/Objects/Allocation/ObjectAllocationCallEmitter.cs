// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;

// Where the runtime inlines its functions, allocate_object also takes whether the layout has references: with the size,
// that selects the collector's run, so the inlined allocation is a bump of a constant run. Elsewhere allocate finds the
// run from the registered type.
internal sealed class ObjectAllocationCallEmitter(
    IAddressInstructionEmitter addresses,
    IRuntimeImportCallEmitter runtime) : IObjectAllocationCallEmitter
{
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IRuntimeImportCallEmitter _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));

    public void Emit(IWasmInstructionWriter code, ObjectAllocationPolicy policy, ObjectLayout layout)
    {
        ArgumentNullException.ThrowIfNull(code);
        _addresses.Emit(code, layout.Size);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(layout.TypeId)));
        if (!policy.Inline)
        {
            _runtime.Emit(code, RuntimeImportSymbol.Allocate, policy.Selection);
            return;
        }
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(layout.ReferenceOffsets.IsDefaultOrEmpty ? 0 : 1)));
        _runtime.Emit(code, RuntimeImportSymbol.AllocateObject, policy.Selection);
    }
}
