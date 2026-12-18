// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// A null Condition is an unconditional loop: its body leaves only through
// nested exception regions, whose continuations break, continue or return.
internal sealed record LoopRegion(
    int Header,
    int? Condition,
    int Continue,
    int ConditionExit,
    int Exit,
    ImmutableHashSet<int> CoreComponent,
    ImmutableHashSet<int> BodyComponent,
    ImmutableHashSet<int> ConditionExitComponent)
{
    public ImmutableHashSet<int> Component =>
        BodyComponent.Union(ConditionExitComponent);
}

internal sealed record ControlFlowDomain(
    int Entry,
    ImmutableHashSet<int> Blocks);

internal sealed record NaturalLoopCandidate(
    ImmutableHashSet<int> Component,
    ControlFlowDomain Domain);

internal sealed record ExceptionGroupSource(
    int TryOffset,
    int TryLength,
    ImmutableArray<CilExceptionRegion> Regions)
{
    public int TryEnd => checked(TryOffset + TryLength);

    // Where the group's code ends: its try's end or its last handler's, whichever is later, as a handler may come before
    // its try (ECMA-335 II.19).
    public int Extent => Math.Max(TryEnd, Regions.Max(region =>
        checked(region.HandlerOffset + region.HandlerLength)));
}

internal enum ExceptionScopeKind
{
    Protected,
    Filter,
    Handler,
}

internal readonly record struct ExceptionScope(
    ExceptionScopeKind Kind,
    int ClauseIndex,
    int Start,
    int End);
