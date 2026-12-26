// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitCodeRenumberer
{
    // The numbers a unit's code takes as this compile's answers to the unit's queries give them.
    UnitRenumbering Renumber(UnitSegment segment, UnitRecord unit);
}
