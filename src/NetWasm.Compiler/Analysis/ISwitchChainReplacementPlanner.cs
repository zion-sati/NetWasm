// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface ISwitchChainReplacementPlanner
{
    // The instructions that take the one or two targets of a lowered switch chain of `cases` cases, case `index` going
    // to targets[index] (distinct holds the distinct targets): a range check for one target, a bit test of a constant
    // mask, through the local, for two. finalPop is the chain's last instruction, which a bit test's out-of-range branch
    // reaches and which a range check makes unnecessary.
    ImmutableArray<ReplacementInstruction> Plan(int cases, int[] targets, int[] distinct, CilInstruction finalPop, int local);
}
