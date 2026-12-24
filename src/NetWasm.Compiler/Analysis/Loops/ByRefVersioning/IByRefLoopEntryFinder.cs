// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal interface IByRefLoopEntryFinder
{
    // The branches from outside [head, back] into it, other than the jump before its head, when each reaches the
    // condition, so the loop is entered only at its condition (specialization can leave two jumps there: upstream's
    // `if (default(T) != null || ...)` before its search loops), and the back edges of loops it holds, every branch inside
    // back short of the head but its own back edge; null otherwise. Only the branches into the range are looked at, found
    // by their target.
    (List<int> Entries, List<(int Target, int Source)> Nested)? Find(
        (int Target, int Source)[] branches, int head, int condition, int back);
}
