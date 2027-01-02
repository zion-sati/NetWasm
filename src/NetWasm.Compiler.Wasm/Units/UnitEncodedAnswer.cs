// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// An answer's encoding: its head, then the list many answers share, empty where it ends in none. The answers a compile gives of one
/// list hold the same memory, since a call on object lists every type that overrides the method, megabytes of them in a large program.
/// </summary>
internal readonly record struct UnitEncodedAnswer(ReadOnlyMemory<byte> Head, ReadOnlyMemory<byte> Tail)
{
    public int Length => Head.Length + Tail.Length;

    // The program's numbers in the head, in its order; no list many answers share holds any.
    public ImmutableArray<UnitEncodedNumber> Numbers { get; init; } = [];

    // Whether the answers of the same list hold the tail in the same memory; an answer read from a segment has its own.
    public bool SharesTail { get; init; }
}
