// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class TypeObjectRegistrationEmitter(IRuntimeImportResolver runtimeImports, IAddressInstructionEmitter addresses) : ITypeObjectRegistrationEmitter
{
    private readonly IRuntimeImportResolver _runtimeImports = runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));

    public void Emit(IWasmInstructionWriter code, ImmutableArray<TypeObjectRun> runs, RuntimeImportSelection imports)
    {
        ArgumentNullException.ThrowIfNull(code);
        foreach (var run in runs)
        {
            _addresses.Emit(code, run.Address);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(run.Count)));
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(run.Size)));
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call,
                WasmInstructionOperand.Unsigned((uint)_runtimeImports.Resolve(RuntimeImportSymbol.RegisterTypeObjects, imports))));
        }
    }

    public void Emit(IWasmInstructionWriter code, SharedArrayTargetTable table, RuntimeImportSelection imports)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(table);
        _addresses.Emit(code, table.Address);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(table.Count)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)_runtimeImports.Resolve(RuntimeImportSymbol.RegisterSharedArrays, imports))));
    }
}
