// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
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

// A reference the body stores into a field (stfld or stsfld at the offset), and what it needs to be not null (null where
// it may be null).
internal readonly record struct NonNullFieldStore(EntityKey Field, int Offset, ImmutableHashSet<string>? Needs);

// What a body's blocks start with, by block index, and the methods a body that returns a reference needs to return no
// null: null where a ret may return null, or where it returns no reference.
internal sealed class NonNullFlow(NonNullBlockEntry?[] entries, BlockLocalValues<ImmutableHashSet<string>?> locals,
    ImmutableHashSet<string>? returns)
{
    // A field's name among the needs, which no method's canonical name can be: a value loaded from the field needs it.
    internal static string FieldNeed(EntityKey field) => "field " + field;

    private readonly NonNullBlockEntry?[] _entries = entries;

    public ImmutableHashSet<string>? Returns { get; } = returns;

    // The references the body's reachable blocks store into fields, instance and static.
    public ImmutableArray<NonNullFieldStore> FieldStores { get; init; } = [];

    // The offsets of the brtrue and brfalse that test a reference no path makes null, whatever the methods called return.
    public ImmutableArray<int> ProvenTests { get; init; } = [];

    // The offsets of the callvirts and reads of an object's type whose receiver no path makes null, whatever the methods called return.
    public ImmutableArray<int> ProvenReceivers { get; init; } = [];

    // Whether another solution of the same body says the same.
    internal bool Matches(NonNullFlow other) =>
        Same(Returns, other.Returns) && ProvenTests.SequenceEqual(other.ProvenTests) &&
        ProvenReceivers.SequenceEqual(other.ProvenReceivers) && FieldStores.Length == other.FieldStores.Length &&
        FieldStores.Zip(other.FieldStores).All(static pair => pair.First.Field == pair.Second.Field &&
            pair.First.Offset == pair.Second.Offset && Same(pair.First.Needs, pair.Second.Needs)) &&
        _entries.Zip(other._entries).All(static pair => pair.First is null
            ? pair.Second is null
            : pair.Second is { } second && pair.First.Stack.Zip(second.Stack).All(static needs => Same(needs.First, needs.Second)));

    private static bool Same(ImmutableHashSet<string>? needs, ImmutableHashSet<string>? others) =>
        needs is null ? others is null : others is not null && needs.SetEquals(others);

    // What the block's stack values need, from the bottom.
    internal ImmutableHashSet<string>?[] Stack(int block) => _entries[block]!.Stack;

    // What a local needs as the block starts: null where it may be null, and for a local not followed across blocks.
    internal ImmutableHashSet<string>? Local(int block, int local) => locals.Read(_entries[block]!.Locals, local);
}
