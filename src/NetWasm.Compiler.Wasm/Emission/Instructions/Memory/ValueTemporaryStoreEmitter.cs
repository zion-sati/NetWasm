// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Memory;

// Moves the value on the stack to its temporary. The temporaries hold integers, so a floating value goes in by its bits.
internal sealed class ValueTemporaryStoreEmitter(IValueTemporarySelector temporaries) : IValueTemporaryStoreEmitter
{
    private readonly IValueTemporarySelector _temporaries = temporaries ?? throw new ArgumentNullException(nameof(temporaries));

    public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, CliValueKind kind)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(context);
        if (kind == CliValueKind.F4) code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32ReinterpretF32));
        else if (kind == CliValueKind.F8) code.Write(WasmInstruction.NoOperand(WasmOpcodes.I64ReinterpretF64));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)_temporaries.Select(context, kind))));
    }
}
