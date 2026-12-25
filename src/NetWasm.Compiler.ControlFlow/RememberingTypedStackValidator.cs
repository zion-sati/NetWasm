// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ControlFlow;

// Most rules leave most bodies as they are, so the next rule asks for the stacks of the same graph.
internal sealed class RememberingTypedStackValidator(
    ITypedStackValidator stacks,
    IRecentResults<ControlFlowGraph, ValidatedControlFlowGraph> recent) : ITypedStackValidator
{
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IRecentResults<ControlFlowGraph, ValidatedControlFlowGraph> _recent =
        recent ?? throw new ArgumentNullException(nameof(recent));

    public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => _recent.Get(graph, _stacks.Validate);
}
