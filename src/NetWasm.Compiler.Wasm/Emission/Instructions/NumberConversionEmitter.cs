// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions;

// The number on the stack, of a primitive type, becomes the target's kind as an unchecked C# conversion makes it. A number
// that is of that kind already stays as it is.
internal sealed class NumberConversionEmitter : INumberConversionEmitter
{
    private static readonly FrozenDictionary<(CliValueKind Source, CliValueKind Target), (byte Signed, byte Unsigned)> s_conversions =
        new Dictionary<(CliValueKind, CliValueKind), (byte, byte)>
        {
            [(CliValueKind.I4, CliValueKind.I8)] = (WasmOpcodes.I64ExtendI32Signed, WasmOpcodes.I64ExtendI32Unsigned),
            [(CliValueKind.I8, CliValueKind.I4)] = (WasmOpcodes.I32WrapI64, WasmOpcodes.I32WrapI64),
            [(CliValueKind.I4, CliValueKind.F4)] = (WasmOpcodes.F32ConvertI32Signed, WasmOpcodes.F32ConvertI32Unsigned),
            [(CliValueKind.I8, CliValueKind.F4)] = (WasmOpcodes.F32ConvertI64Signed, WasmOpcodes.F32ConvertI64Unsigned),
            [(CliValueKind.I4, CliValueKind.F8)] = (WasmOpcodes.F64ConvertI32Signed, WasmOpcodes.F64ConvertI32Unsigned),
            [(CliValueKind.I8, CliValueKind.F8)] = (WasmOpcodes.F64ConvertI64Signed, WasmOpcodes.F64ConvertI64Unsigned),
            [(CliValueKind.F4, CliValueKind.F8)] = (WasmOpcodes.F64PromoteF32, WasmOpcodes.F64PromoteF32),
        }.ToFrozenDictionary();

    public void Emit(IWasmInstructionWriter code, CliTypeIdentity source, CliValueKind target)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(source);
        if (!s_conversions.TryGetValue((source.StackKind, target), out var conversion)) return;
        code.Write(WasmInstruction.NoOperand(IsUnsigned(source) ? conversion.Unsigned : conversion.Signed));
    }

    private static bool IsUnsigned(CliTypeIdentity type) => type.CanonicalName is
        "primitive:u1" or "primitive:u2" or "primitive:u4" or "primitive:u8" or "primitive:char";
}
