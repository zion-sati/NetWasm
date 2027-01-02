// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// Fuses the queries one reader finds, as many together as there is room for: each fusion goes through the whole method, so
// one for each query would take a method with many of them the square of its size.
//
// Where all of them gained, what is left is planned anew: a fusion can bring calls that make an object, as the call that
// joins a second condition on a query to the first. Those that did not are left as they are and the others tried again, and
// no new ones with them, for one of those may fail the batch anew. Where none did, one of them may have taken all the room,
// so half as many are tried next, down to one. A method that is about as large as it may get has no room for any.
//
// An attempt plans the whole method again for each object and each call it goes into, so its cost grows with the queries it
// has and with the method. In a large method fewer are tried together: one that gains nothing then loses less.
//
// A pass tries again what the one before it left: that one's calls alone gained nothing, but this one's may take their object,
// as `Made().Take(3)` does, whose Take makes an iterator only once it knows which one it is given.
internal sealed class QueryFusionPass(IQueryCallReader queries, IBatchFuser fuser) : IQueryFusionPass
{
    private readonly IQueryCallReader _queries = queries ?? throw new ArgumentNullException(nameof(queries));
    private readonly IBatchFuser _fuser = fuser ?? throw new ArgumentNullException(nameof(fuser));

    // How many instructions the bodies opened may have together, for each instruction of the method and of what its calls
    // bring: enough to try a query in the whole method by itself this many times.
    internal const int WorkFactor = 16;

    // What a query needs while it is fused.
    internal const int InstructionsPerQuery = 128;

    // How many instructions the attempts of all the passes that gained nothing may go through together. Each goes through the
    // whole method, so in one of thousands of instructions those that lead nowhere would take most of the time. The queries left
    // then run as they were written.
    internal const long MaximumWaste = 30_000;

    // How often calls of one line are opened, each time those that the fusion before brought there.
    internal const int MaximumOpenings = 8;

    public QueryFusionProgress Fuse(MethodInstanceModel method, QueryFusionProgress progress)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(progress);
        var (body, work, waste) = progress;
        var openings = ImmutableDictionary<int, int>.Empty;
        for (var most = int.MaxValue; work > 0 && waste > 0;)
        {
            var room = (ManagedInliningBudget.MaximumInstructions - body.NonNopInstructionCount) / InstructionsPerQuery;
            if (room <= 0) break;
            ImmutableArray<QueryCalls> batch =
            [
                .. _queries.Read(body).Where(query => query.Lines.All(line => openings.GetValueOrDefault(line) < MaximumOpenings)).Take(Math.Min(room, most)),
            ];
            if (batch.IsEmpty) break;
            // Half of what is left, so that the halves of a batch that took longer have their turn.
            var fusion = _fuser.Fuse(method, body, batch, waste / 2);
            work += (long)WorkFactor * Math.Max(0, fusion.Brought) - fusion.Opened;
            if (fusion.Fused is null) waste -= fusion.Walked;
            if (fusion.Fused is { } fused)
            {
                body = fused;
                openings = openings.SetItems(batch.SelectMany(static query => query.Lines).Distinct()
                    .Select(line => KeyValuePair.Create(line, openings.GetValueOrDefault(line) + 1)));
                most = (int)Math.Min(int.MaxValue, 2L * most);
            }
            else if (!fusion.HadRoom && batch.Length > 1)
            {
                // One may have taken what the others needed, or all of them took longer than they may.
                most = batch.Length / 2;
            }
            else
            {
                openings = openings.SetItems(batch.Except(fusion.Gained).SelectMany(static query => query.Lines).Distinct()
                    .Select(static line => KeyValuePair.Create(line, MaximumOpenings)));
                if (!fusion.Gained.IsEmpty) most = fusion.Gained.Length;
            }
        }
        return new(body, work, waste);
    }
}
