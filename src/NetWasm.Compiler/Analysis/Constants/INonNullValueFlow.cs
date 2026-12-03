// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface INonNullValueFlow
{
    // What the body's values need to be references that are not null, at each block's entry and at its rets.
    NonNullFlow Solve(ManagedMethodBody method, IReadOnlyDictionary<string, DispatchCallSiteModel> sites);
}

// What a block starts with: for each stack value, and for each local that crosses blocks (BlockLocalValues), the methods
// it needs to be a reference that is not null (none: it is one), or null where it may be null.
internal sealed record NonNullBlockEntry(ImmutableHashSet<string>?[] Stack, LocalValueTrie<ImmutableHashSet<string>?> Locals);

// What a body's blocks start with, by block index, and the methods a body that returns a reference needs to return no
// null: null where a ret may return null, or where it returns no reference.
internal sealed class NonNullFlow(NonNullBlockEntry?[] entries, BlockLocalValues<ImmutableHashSet<string>?> locals,
    ImmutableHashSet<string>? returns)
{
    public ImmutableHashSet<string>? Returns { get; } = returns;

    // What the block's stack values need, from the bottom.
    internal ImmutableHashSet<string>?[] Stack(int block) => entries[block]!.Stack;

    // What a local needs as the block starts: null where it may be null, and for a local not followed across blocks.
    internal ImmutableHashSet<string>? Local(int block, int local) => locals.Read(entries[block]!.Locals, local);
}
