// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.StructResults;

// Writes a struct argument passed by its fields to memory, from the parameters it arrived in, as
// StructFieldStoreEmitter writes any struct held in locals.
internal static class FieldArgumentStoreEmitter
{
    public static void Emit(IWasmInstructionWriter code, WasmTargetLayout target, FieldArgument argument, int addressLocal,
        VectorScratch? vectorScratch)
    {
        ArgumentNullException.ThrowIfNull(argument);
        var parameters = new int[argument.Shape.Fields.Length];
        for (var field = 0; field < parameters.Length; field++) parameters[field] = argument.FirstParameter + field;
        StructFieldStoreEmitter.Emit(code, target, argument.Shape, parameters,
            writer => writer.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)addressLocal))),
            vectorScratch);
    }
}
