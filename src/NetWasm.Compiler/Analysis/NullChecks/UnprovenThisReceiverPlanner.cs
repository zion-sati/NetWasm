// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks;

// The constructed receiver planner for a body on its own, whose this no caller has proven non-null.
internal sealed class UnprovenThisReceiverPlanner(IConstructedReceiverPlanner receivers) : IObjectNullCheckPlanner
{
    private readonly IConstructedReceiverPlanner _receivers = receivers ?? throw new ArgumentNullException(nameof(receivers));

    public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow) => _receivers.Plan(controlFlow, thisIsNonNull: false);
}
