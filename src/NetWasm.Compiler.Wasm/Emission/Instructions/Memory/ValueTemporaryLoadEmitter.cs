// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Memory;

// Puts the value of a temporary back on the stack, a floating one from its bits.
internal sealed class ValueTemporaryLoadEmitter(IValueTemporarySelector temporaries) : IValueTemporaryLoadEmitter
{
    private readonly IValueTemporarySelector _temporaries = temporaries ?? throw new ArgumentNullException(nameof(temporaries));

    public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, CliValueKind kind)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(context);
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)_temporaries.Select(context, kind))));
        if (kind == CliValueKind.F4) code.Write(WasmInstruction.NoOperand(WasmOpcodes.F32ReinterpretI32));
        else if (kind == CliValueKind.F8) code.Write(WasmInstruction.NoOperand(WasmOpcodes.F64ReinterpretI64));
    }
}
