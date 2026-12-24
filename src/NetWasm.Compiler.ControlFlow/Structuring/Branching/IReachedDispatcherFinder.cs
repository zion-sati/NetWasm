// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// The dispatcher that holds the block two arms rejoin at, when an arm reaches that dispatcher before the block; or null.
internal interface IReachedDispatcherFinder
{
    ImmutableHashSet<int>? Find(ControlFlowStructuringState state, ConditionalArms arms, int? join, ImmutableHashSet<int> allowed);
}
