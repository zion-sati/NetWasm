// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface IStateComparisonDecider
{
    // The outcome of a branch comparing the state, less `start`, with a constant, for every state it can hold; null for
    // an operation that is no such branch.
    StateTestOutcome? Decide(CilOperation operation, CilOperand target, StateSet states, int start, int constant);
}
