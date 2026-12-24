// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// An innermost loop that cannot start a collection and has counters: one a rewrite can give a reference that moves
// with a counter.
internal sealed record CountedLoop(InnermostLoop Loop, ImmutableArray<LoopCounter> Counters);

internal interface ICountedLoopFinder
{
    // The body's innermost loops that cannot start a collection, with their counters, for those that have any.
    ImmutableArray<CountedLoop> Find(CilMethodBody body, MethodBranchLayout layout, IReadOnlySet<(bool Argument, int Index)> addressed);
}

// Facade: the innermost loops, those the quiet prover passes, and their counters.
internal sealed class CountedLoopFinder(IInnermostLoopFinder loops, IQuietLoopProver quiet, ILoopCounterFinder counters)
    : ICountedLoopFinder
{
    private readonly IInnermostLoopFinder _loops = loops ?? throw new ArgumentNullException(nameof(loops));
    private readonly IQuietLoopProver _quiet = quiet ?? throw new ArgumentNullException(nameof(quiet));
    private readonly ILoopCounterFinder _counters = counters ?? throw new ArgumentNullException(nameof(counters));

    public ImmutableArray<CountedLoop> Find(
        CilMethodBody body, MethodBranchLayout layout, IReadOnlySet<(bool Argument, int Index)> addressed)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(layout);
        var counted = ImmutableArray.CreateBuilder<CountedLoop>();
        foreach (var loop in _loops.Find(layout))
        {
            if (!_quiet.Proves(body.Instructions, loop.Head, loop.Back)) continue;
            var counters = _counters.Find(body, layout, loop.Head, loop.Back, addressed);
            if (!counters.IsEmpty) counted.Add(new(loop, counters));
        }
        return counted.ToImmutable();
    }
}
