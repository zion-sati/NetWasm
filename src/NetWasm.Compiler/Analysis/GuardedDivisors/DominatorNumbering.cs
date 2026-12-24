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

// The dominator tree of a body's reachable blocks, with each block's place in a preorder walk of it and the last place in
// its subtree: a block dominates exactly the blocks numbered from its own place to its last.
internal sealed record DominatorNumbering(
    IReadOnlyList<int> Roots,
    IReadOnlyDictionary<int, List<int>> Children,
    Dictionary<int, int> Enter,
    Dictionary<int, int> Exit);
