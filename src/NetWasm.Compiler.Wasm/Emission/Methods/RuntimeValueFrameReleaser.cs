// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal sealed class RuntimeValueFrameReleaser(IRuntimeImportResolver runtimeImports) : IValueFrameReleaser
{
    private readonly IRuntimeImportResolver _runtimeImports =
        runtimeImports ?? throw new ArgumentNullException(nameof(runtimeImports));

    public void Release(IWasmInstructionWriter code, int frameLocal, int size)
    {
        ArgumentNullException.ThrowIfNull(code);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)frameLocal)));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call,
            WasmInstructionOperand.Unsigned((uint)_runtimeImports.Resolve(RuntimeImportSymbol.ValueFrameLeave))));
    }
}
