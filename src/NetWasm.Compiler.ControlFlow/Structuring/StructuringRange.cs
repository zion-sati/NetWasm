// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Part of a method structured on its own: a protected block's or a handler's blocks, entered at Entry. An edge that
// leaves the blocks (a protected block's leave) ends its block, as a return does.
// Exits are blocks outside it that an edge out of it may go to: each is laid out as the end of the code that reaches it,
// whatever it goes on to.
internal sealed record StructuringRange(int Entry, ImmutableHashSet<int> Blocks)
{
    public ImmutableHashSet<int> Exits { get; init; } = [];

    // The protected blocks in it, each by its first block, which stands for all of its code and leaves for its
    // continuations' targets.
    public ImmutableDictionary<int, StructuredExceptionGroupDraft> Groups { get; init; } =
        ImmutableDictionary<int, StructuredExceptionGroupDraft>.Empty;
}
