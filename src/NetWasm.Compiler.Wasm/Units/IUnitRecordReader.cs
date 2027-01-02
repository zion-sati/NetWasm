// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitRecordReader
{
    // A unit's record as a managed value, for compaction; restoring never needs it. Its numbers are this compile's.
    CompiledUnit Read(UnitSegment segment, UnitRecord unit);
}
