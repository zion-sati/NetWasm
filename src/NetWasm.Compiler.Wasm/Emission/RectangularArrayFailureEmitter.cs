// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission;

// One block for each exception the failures can throw, innermost first, and a br_table on the failure: each failure
// leaves as many blocks as its exception's place and throws it; a value past the failures throws failure 0's (out of
// memory, IRectangularArrayFailureEmitter). A single exception needs no table.
internal sealed class RectangularArrayFailureEmitter(IImplicitExceptionEmitter exceptions) : IRectangularArrayFailureEmitter
{
    public void Emit(
        IWasmInstructionWriter code,
        Action shapeAddress,
        IReadOnlyList<ManagedExceptionKind> kinds,
        OptionalFunctionIndex throwFunctionIndex)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(shapeAddress);
        ArgumentNullException.ThrowIfNull(kinds);
        var thrown = kinds.Distinct().ToArray();
        if (thrown.Length == 1)
        {
            exceptions.Emit(code, thrown[0], throwFunctionIndex);
            return;
        }

        foreach (var _ in thrown)
        {
            code.Write(WasmInstruction.WithOperand(
                WasmOpcodes.Block,
                WasmInstructionOperand.BlockType(WasmOpcodes.EmptyBlockType)));
        }
        shapeAddress();
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Load, WasmInstructionOperand.Memory(2, 0)));
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.BranchTable,
            WasmInstructionOperand.BranchTable(
                [.. kinds.Select(kind => (uint)Array.IndexOf(thrown, kind))],
                0)));
        foreach (var kind in thrown)
        {
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
            exceptions.Emit(code, kind, throwFunctionIndex);
        }
    }
}
