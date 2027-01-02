// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// The blocks that a group's continuations which run on after it are entered at, the blocks where their code ends by going
// on with the loop around them or out of it, and the offsets it lies between.
internal sealed record RunningContinuations(
    ImmutableArray<int> Entries,
    ImmutableHashSet<int> Stops,
    int Start,
    int End);
