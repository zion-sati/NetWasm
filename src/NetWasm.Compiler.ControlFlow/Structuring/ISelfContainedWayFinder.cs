// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface ISelfContainedWayFinder
{
    // The entries whose code ends by itself, with the method or in a leave, and hasn't met another entry's by then. The
    // code isn't read any further than until all that still run on have met, or one alone runs on: that one may come to
    // code of these later.
    ImmutableHashSet<int> Find(ControlFlowGraph graph, IReadOnlyCollection<int> entries, Func<int, bool> isCode);
}
