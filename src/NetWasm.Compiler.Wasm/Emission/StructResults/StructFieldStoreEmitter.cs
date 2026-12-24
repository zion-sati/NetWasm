// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.StructResults;

// Writes a struct held field by field in locals (one per field, in field order: a call's results, or the parameters an
// argument arrived in) to memory: each field at its offset from the address, at the width it has, then zero in the
// padding the fields do not cover, as a whole copy of the value would leave it. A later read of a field loads exactly
// what one store wrote, so it forwards from that store.
internal static class StructFieldStoreEmitter
{
    // Takes a call's results off the stack into the locals that hold them field by field.
    public static void Take(IWasmInstructionWriter code, ImmutableArray<int> locals)
    {
        for (var index = locals.Length - 1; index >= 0; index--)
        {
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)locals[index])));
        }
    }

    public static void Emit(IWasmInstructionWriter code, WasmTargetLayout target, StructResultShape shape,
        IReadOnlyList<int> locals, Action<IWasmInstructionWriter> emitAddress, VectorScratch? scratch, int offset = 0)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(locals);
        ArgumentNullException.ThrowIfNull(emitAddress);
        if (locals.Count != shape.Fields.Length)
            throw new ArgumentException("One local per field is required.", nameof(locals));
        for (var index = 0; index < locals.Count; index++)
        {
            var field = shape.Fields[index];
            emitAddress(code);
            code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)locals[index])));
            // A Vector3 field arrives as a v128 and stores 12 bytes, through the method's vector scratch.
            ManagedMemoryEmitter.EmitStoreByType(code, target, checked(offset + field.Offset), field.Type, field.Size, scratch);
        }
        StructPaddingEmitter.Emit(code, target, shape, emitAddress, offset);
    }
}
