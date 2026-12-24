// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal interface IPassedTargetFinder
{
    // The target each scope the leaves pass out of, but the first each exits, leads to. Every leave that exits more
    // than one scope counts, chained or not.
    ScopePassage Find(IReadOnlyDictionary<int, LeaveExit> exits);
}
