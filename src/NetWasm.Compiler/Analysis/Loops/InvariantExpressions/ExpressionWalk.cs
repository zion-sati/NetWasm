// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

// A run of instructions as far as it has been read: the state on the path that falls into the next instruction,
// whether any does, the states waiting where its branches land, and how many branches it has.
internal sealed class ExpressionWalk
{
    public ExpressionState State { get; set; } = new([], []);
    public bool Reachable { get; set; } = true;
    public Dictionary<int, ExpressionState> Pending { get; } = [];
    public int Branches { get; set; }
}
