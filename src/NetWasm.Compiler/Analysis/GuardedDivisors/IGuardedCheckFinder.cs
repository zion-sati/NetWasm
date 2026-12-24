// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GuardedDivisors;

using Slot = (bool Argument, int Index);

internal interface IGuardedCheckFinder
{
    // The offsets, among the checks', whose divisor is a slot some test above found non-zero.
    ImmutableHashSet<int> Find(
        ControlFlowGraph graph, DominatorNumbering numbering, Dictionary<int, Slot> tests, IReadOnlySet<int> checks);
}
