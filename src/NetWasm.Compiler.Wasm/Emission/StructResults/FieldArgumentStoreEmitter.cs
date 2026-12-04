// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.StructResults;

// Writes a struct argument passed by its fields to memory: each field from its parameter, at the width it has, then
// zero in the padding the fields do not cover, as a whole copy of the argument would leave it. A later read of a field
// loads exactly what one store wrote, so it forwards from that store.
internal static class FieldArgumentStoreEmitter
{
    public static void Emit(IWasmInstructionWriter code, WasmTargetLayout target, FieldArgument argument, int addressLocal,
        VectorScratch? vectorScratch)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(argument);
        var fields = argument.Shape.Fields;
        for (var field = 0; field < fields.Length; field++)
        {
            Get(code, addressLocal);
            Get(code, argument.FirstParameter + field);
            // A Vector3 field arrives as a v128 and stores 12 bytes, through the method's vector scratch.
            ManagedMemoryEmitter.EmitStoreByType(code, target, fields[field].Offset, fields[field].Type,
                fields[field].Size, vectorScratch);
        }
        StructPaddingEmitter.Emit(code, target, argument.Shape, writer => Get(writer, addressLocal));
    }

    private static void Get(IWasmInstructionWriter code, int local) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)local)));
}
