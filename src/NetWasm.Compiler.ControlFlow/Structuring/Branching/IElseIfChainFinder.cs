// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// The else-if chain a branch starts: while one arm of the condition is a closed region and the other starts the next
// condition, entered from this one alone, that condition joins the chain. Empty when the branch starts none.
internal interface IElseIfChainFinder
{
    IReadOnlyList<ElseIfLink> Find(
        ControlFlowStructuringState state,
        BasicBlock block,
        ConditionalArms arms,
        int join,
        ImmutableHashSet<int> allowed);
}
