// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface ILoopHeaderFinder
{
    // Each block in a loop with the header of the innermost one, and each header with that of the loop around its own.
    IReadOnlyDictionary<int, int> Find(BlockWalk walk);
}
