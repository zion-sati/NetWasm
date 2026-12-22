// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal interface IMovableCallFinder
{
    // The pure calls of a loop whose arguments are invariant, each with its window, in the order of the calls.
    ImmutableArray<MovableCall> Find(CallHoistingState state, int jump, int end, HashSet<(bool Argument, int Index)> written);
}
