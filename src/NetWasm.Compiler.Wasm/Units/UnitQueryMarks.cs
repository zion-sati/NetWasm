// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>What the current compile found of each query a segment recorded: whether its answer still holds.</summary>
internal sealed class UnitQueryMarks(int count)
{
    internal const int Unknown = 0;
    internal const int Valid = 1;
    internal const int Unbuildable = 2;
    internal const int Failed = 3;
    internal const int Changed = 4;
    // Valid, with other numbers than the segment holds.
    internal const int Renumbered = 5;

    private readonly int[] _marks = new int[count];

    internal ref int Of(int id) => ref _marks[id];
}
