// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>What the last compile's unit of a method was compiled from, for a method that is as that compile had it.</summary>
internal interface IKeptUnitInputReader
{
    // Null where it kept no unit.
    UnitFingerprint? Read(string identity);
}
