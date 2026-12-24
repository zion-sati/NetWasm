// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal interface IStateEntryFinder
{
    // The method's start, first, and then its handlers and filters.
    ImmutableArray<StateEntry> Find(StateThreadedMethod method);
}
