// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The summaries a flow may take instead of summarizing a body again.
internal interface IReceiverFlowSummaryMemo
{
    // The body's summary: one remembered for the same body and guards whose calls are each still a dispatch site or still
    // not one, else the one make gives, which is remembered. Asked from several threads at once, each for its own body.
    ReceiverFlowSummaryRecall Recall(ReceiverFlowSummaryRequest request, Func<string, bool> isDispatchSite,
        Func<MadeReceiverFlowSummary> make);
}

// A body's summary, and whether it was made now rather than remembered.
internal readonly record struct ReceiverFlowSummaryRecall(ReceiverFlowSummary Summary, bool Made);

// A flow no other flow follows (a finished program's): it makes every summary and keeps none.
internal sealed class NoReceiverFlowSummaryMemo : IReceiverFlowSummaryMemo
{
    public static NoReceiverFlowSummaryMemo Instance { get; } = new();

    private NoReceiverFlowSummaryMemo()
    {
    }

    public ReceiverFlowSummaryRecall Recall(ReceiverFlowSummaryRequest request, Func<string, bool> isDispatchSite,
        Func<MadeReceiverFlowSummary> make)
    {
        ArgumentNullException.ThrowIfNull(make);
        return new(make().Summary, Made: true);
    }
}

// The summaries the last full flow made, for the flow a restart runs over the next closure build (ReceiverFlowRestart).
// A summary depends on the body and the compile's services, and on two things the build's ledger answers: the groups its
// comparisons guard and whether each call it asked about is a dispatch site. A restart's build reads the same body for
// every method no reduction rewrote, so where the guards and each answer are unchanged the summary is the one the last
// flow made, and its observer has been told it already. A restart summarized every body again: on the issue-253
// SampleApp at O0, the restart's flow spent 45% of its time and 62% of its 10 GB on summaries and their fingerprints.
// With verifies (the compile's VerifyRoundReuse), each summary remembered is checked against a fresh one and a
// difference fails the compile.
internal sealed class ReceiverFlowSummaryMemo(bool verifies = false) : IReceiverFlowSummaryMemo
{
    private sealed record Entry(
        ValidatedControlFlowGraph ControlFlow,
        IReadOnlyDictionary<int, int>? Guarded,
        ImmutableArray<(string Key, bool IsSite)> Asked,
        ReceiverFlowSummary Summary);

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public ReceiverFlowSummaryRecall Recall(ReceiverFlowSummaryRequest request, Func<string, bool> isDispatchSite,
        Func<MadeReceiverFlowSummary> make)
    {
        ArgumentNullException.ThrowIfNull(isDispatchSite);
        ArgumentNullException.ThrowIfNull(make);
        var name = request.Body.Method.CanonicalName;
        if (_entries.TryGetValue(name, out var entry) && Holds(entry, request, isDispatchSite))
        {
            if (verifies && ReceiverFlowFingerprint.Of(name, make().Summary) != ReceiverFlowFingerprint.Of(name, entry.Summary))
                throw new InvalidOperationException($"a remembered receiver flow summary differs from a fresh one: {name}");
            return new(entry.Summary, Made: false);
        }
        var made = make();
        _entries[name] = new(request.Body.ControlFlow, request.Guarded, made.Asked, made.Summary);
        return new(made.Summary, Made: true);
    }

    private static bool Holds(Entry entry, ReceiverFlowSummaryRequest request, Func<string, bool> isDispatchSite)
    {
        if (!ReferenceEquals(entry.ControlFlow, request.Body.ControlFlow) || !SameGuards(entry.Guarded, request.Guarded)) return false;
        foreach (var (key, isSite) in entry.Asked)
        {
            if (isDispatchSite(key) != isSite) return false;
        }
        return true;
    }

    private static bool SameGuards(IReadOnlyDictionary<int, int>? first, IReadOnlyDictionary<int, int>? second)
    {
        if (ReferenceEquals(first, second)) return true;
        if (first is null || second is null || first.Count != second.Count) return false;
        foreach (var (offset, group) in first)
        {
            if (!second.TryGetValue(offset, out var other) || other != group) return false;
        }
        return true;
    }
}
