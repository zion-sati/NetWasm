// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Units;

internal interface IUnitAskedQueryReader
{
    // The queries of a segment that its units at the given offsets ask (UnitQueryBits).
    byte[] Read(UnitSegment segment, IReadOnlyList<int> units);
}
