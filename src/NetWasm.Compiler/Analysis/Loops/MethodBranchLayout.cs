// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// A method body's branches and blocks, read once for its loops: each instruction's index by offset, each branch's
// target as an index (-1 for none), the branches to each index, the offsets something lands on (a branch target or a
// block's edge), how many instructions before each index something lands on, the innermost protected block, filter
// or handler of each instruction as offsets ((-1, -1) for none), and the first return, throw or leave at or after each
// index (the body's length for none).
internal sealed record MethodBranchLayout(
    ImmutableArray<CilInstruction> Instructions,
    Dictionary<int, int> Indices,
    int[] Targets,
    Dictionary<int, List<int>> Sources,
    IReadOnlySet<int> Landings,
    int[] LandedBefore,
    (int Start, int End)[] Blocks,
    int[] Stops);
