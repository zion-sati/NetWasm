// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

internal static class TypeRunMembership
{
    // Leaves whether the type id in the local is in one of the runs, of which there is at least one.
    public static void Emit(IWasmInstructionWriter code, int typeId, ImmutableArray<TypeRun> runs) =>
        Emit(code, typeId, runs, 0, runs.Length);

    // An interface or a widely derived class matches many types, so a test
    // against each one ran every comparison. A few runs are still tested
    // together; more are searched, halving them at each branch, so a test
    // takes a branch per halving and one range check.
    private const int LinearRuns = 4;

    private static void Emit(
        IWasmInstructionWriter code, int typeId, ImmutableArray<TypeRun> runs, int start, int end)
    {
        if (end - start <= LinearRuns)
        {
            for (var index = start; index < end; index++)
            {
                var (first, last, isOneType) = runs[index];
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)typeId)));
                code.Write(WasmInstruction.Constant(first, wide: false));
                if (isOneType)
                {
                    code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Equal));
                }
                else
                {
                    code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Subtract));
                    code.Write(WasmInstruction.LengthConstant(first, last, wide: false));
                    code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32LessThanUnsigned));
                }
                if (index != start)
                {
                    code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32Or));
                }
            }
            return;
        }
        var middle = start + (end - start) / 2;
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)typeId)));
        code.Write(WasmInstruction.Constant(runs[middle].First, wide: false));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32LessThanUnsigned));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.If, WasmInstructionOperand.BlockType(0x7f)));
        Emit(code, typeId, runs, start, middle);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Else));
        Emit(code, typeId, runs, middle, end);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }
}
