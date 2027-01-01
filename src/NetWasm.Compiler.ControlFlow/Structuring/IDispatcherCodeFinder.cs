// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface IDispatcherCodeFinder
{
    // The dispatcher's blocks that are reached from the entry, with the allowed ones that protected blocks among them go on
    // at. The stop follows the dispatcher.
    ImmutableHashSet<int> Find(ControlFlowStructuringState state, ImmutableHashSet<int> dispatcher, int entry, int? stop,
        ImmutableHashSet<int> allowed);
}
