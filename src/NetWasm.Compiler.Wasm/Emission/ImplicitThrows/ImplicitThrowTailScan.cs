// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.ImplicitThrows;

// A failed check's throw, `if; i32.const tag; call managed.throw; unreachable; end` (i64.const on wasm64): where its if
// starts and its end ends, how many blocks of the body are open around it, which of the body's calls its call is, and
// the exception kind its tag names.
internal readonly record struct ImplicitThrowTail(int Start, int End, int Depth, int Call, ManagedExceptionKind Kind);

// A branch target operand: where its LEB128 starts and ends, its value, and how many blocks of the body are open where
// it is read. A value of at least that count names the function's own block.
internal readonly record struct BranchLabel(int Start, int End, uint Value, int Depth)
{
    public bool NamesFunction => Value >= Depth;
}

// What the fold reads of a function body: its throws outside every try_table, its branch targets, both in body order,
// where its code starts and where its last end is.
internal sealed record ImplicitThrowTailScan(
    ImmutableArray<ImplicitThrowTail> Tails,
    ImmutableArray<BranchLabel> Labels,
    int CodeStart,
    int LastEnd)
{
    public static ImplicitThrowTailScan Empty { get; } = new([], [], 0, 0);
}
