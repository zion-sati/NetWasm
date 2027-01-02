// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// The runtime keeps the shadow stack.
internal sealed class RuntimeValueFrameAllocator(
    IAddressInstructionEmitter addresses,
    IRuntimeImportResolver runtimeImports) : IValueFrameAllocator
{
    private readonly IAddressInstructionEmitter _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    private readonly IRuntimeImportResolver _runtimeImports =
        runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));

    public void Allocate(IWasmInstructionWriter code, int size, int frameLocal)
    {
        Allocate(code, writer => _addresses.Emit(writer, size));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)frameLocal)));
    }

    public void Allocate(IWasmInstructionWriter code, Action<IWasmInstructionWriter> size)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(size);
        size(code);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)_runtimeImports.Resolve(RuntimeImportSymbol.ValueFrameEnter))));
    }
}
