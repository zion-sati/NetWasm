// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// Opens the calls of all the queries, and takes the first attempt with which each of them has gained: the attempts go on
// from one another, so what one query gained the next attempt has too. Where some cannot gain, the others are named alone, to be tried without them. Of a query alone every object counts as its own.
internal sealed class BatchFuser(
    ICallOpener opener, IQueryOwnerFinder owners, IQueryPromiseReader promises, IFusionAttemptsFactory attempts, IQueryGainReader gains) : IBatchFuser
{
    private readonly ICallOpener _opener = opener ?? throw new ArgumentNullException(nameof(opener));
    private readonly IQueryOwnerFinder _owners = owners ?? throw new ArgumentNullException(nameof(owners));
    private readonly IQueryPromiseReader _promises = promises ?? throw new ArgumentNullException(nameof(promises));
    private readonly IFusionAttemptsFactory _attempts = attempts ?? throw new ArgumentNullException(nameof(attempts));
    private readonly IQueryGainReader _gains = gains ?? throw new ArgumentNullException(nameof(gains));

    public BatchFusion Fuse(MethodInstanceModel method, CilMethodBody body, ImmutableArray<QueryCalls> batch, long maximumWalk)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(body);
        var before = body.NonNopInstructionCount;
        if (_opener.Open(method, body, [.. batch.SelectMany(static query => query.Calls)]) is not { } opened) return new(null, [], false, before, 0, 0);
        ImmutableArray<ImmutableHashSet<int>> owners = batch.Length == 1
            ? [[.. body.Instructions.Select(static instruction => instruction.LineOffset)]]
            : _owners.Find(body, batch);
        var promises = _promises.Read(body, opened, owners);
        if (promises.Contains(false)) return new(null, [.. batch.Where((_, query) => promises[query])], HadRoom: true, before, 0, 0);
        var size = opened.NonNopInstructionCount;
        ImmutableArray<QueryCalls> gained = [];
        var attempts = _attempts.Create(owners, maximumWalk);
        foreach (var fused in attempts.Attempt(method, opened))
        {
            var gains = _gains.Read(body, opened, fused, owners);
            gained = [.. batch.Where((_, query) => gains[query])];
            if (gained.Length == batch.Length) return new(fused, gained, attempts.HadRoom, size, size - before, attempts.Walked);
        }
        return new(null, gained, attempts.HadRoom, size, size - before, attempts.Walked);
    }
}
