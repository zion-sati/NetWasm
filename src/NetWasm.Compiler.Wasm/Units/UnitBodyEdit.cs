// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>An integer of a function body to write anew: where its LEB128 is, its value now, and whether it is signed.</summary>
internal readonly record struct UnitBodyEdit(int Offset, int Length, long Value, bool IsSigned)
{
    // A module index. Type indices in block and heap types are signed, every other index is unsigned.
    public static UnitBodyEdit Of(WasmIndexOperand operand) => new(operand.Offset, operand.Length, operand.Index, operand.IsSigned33);

    // The program's numbers are in signed constants.
    public static UnitBodyEdit Of(UnitNumberPlace place) => new(place.Offset, place.Length, place.Constant.Value, IsSigned: true);
}
