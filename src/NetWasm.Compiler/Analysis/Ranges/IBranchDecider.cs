// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Ranges;

internal interface IBranchDecider
{
    // Whether a branch that starts with these stack ranges, top last, always goes to its target (true) or never
    // does (false), as its edges narrow them; null when it can go either way or does not branch on a comparison.
    bool? Decide(CilOperation operation, ImmutableArray<IntegerRange?> stack);
}
