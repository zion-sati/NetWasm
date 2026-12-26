// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Wasm.Units;

internal sealed class UnitAskedQueryReader : IUnitAskedQueryReader
{
    public byte[] Read(UnitSegment segment, IReadOnlyList<int> units)
    {
        ArgumentNullException.ThrowIfNull(segment);
        ArgumentNullException.ThrowIfNull(units);
        var asked = new byte[UnitQueryBits.Length(segment.QueryCount)];
        foreach (var unit in units)
        {
            var record = segment.Record(unit);
            for (var query = 0; query < record.QueryCount; query++) UnitQueryBits.Set(asked, record.QueryId(query));
            for (var query = 0; query < record.RootMapQueryCount; query++) UnitQueryBits.Set(asked, record.RootMapQueryId(query));
        }
        return asked;
    }
}
