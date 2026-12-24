// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// Builds the bodies of an else-if chain in order, then what follows its last link up to the join, as recursing into that
// arm would, and returns the chain's region.
internal interface IElseIfChainStructurer
{
    IEnumerable<HeapCall<object?>> Structure(
        IStructuredControlFlowBuilder structuredControlFlowBuilder,
        ControlFlowStructuringState state,
        int join,
        IReadOnlyList<ElseIfLink> links,
        ImmutableHashSet<int> allowed,
        HashSet<int> path);
}
