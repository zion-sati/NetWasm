// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// The summaries a flow may take instead of summarizing a body again.
internal interface IReceiverFlowSummaryMemo
{
    // The body's summary: one remembered for the same body and guards whose calls are each still a dispatch site or still
    // not one, else the one make gives, which is remembered. asked: each call make's summary asked about and whether it
    // was a dispatch site, filled as make runs.
    ReceiverFlowSummaryRecall Recall(ManagedMethodBody body, IReadOnlyDictionary<int, int>? guarded,
        Func<string, bool> isDispatchSite, Func<ReceiverFlowSummary> make,
        IReadOnlyCollection<(string Key, bool IsSite)> asked);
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

    public ReceiverFlowSummaryRecall Recall(ManagedMethodBody body, IReadOnlyDictionary<int, int>? guarded,
        Func<string, bool> isDispatchSite, Func<ReceiverFlowSummary> make,
        IReadOnlyCollection<(string Key, bool IsSite)> asked)
    {
        ArgumentNullException.ThrowIfNull(make);
        return new(make(), Made: true);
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
        (string Key, bool IsSite)[] Asked,
        ReceiverFlowSummary Summary);

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    public ReceiverFlowSummaryRecall Recall(ManagedMethodBody body, IReadOnlyDictionary<int, int>? guarded,
        Func<string, bool> isDispatchSite, Func<ReceiverFlowSummary> make,
        IReadOnlyCollection<(string Key, bool IsSite)> asked)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(isDispatchSite);
        ArgumentNullException.ThrowIfNull(make);
        ArgumentNullException.ThrowIfNull(asked);
        var name = body.Method.CanonicalName;
        if (_entries.TryGetValue(name, out var entry) && Holds(entry, body, guarded, isDispatchSite))
        {
            if (verifies && ReceiverFlowFingerprint.Of(name, make()) != ReceiverFlowFingerprint.Of(name, entry.Summary))
                throw new InvalidOperationException($"a remembered receiver flow summary differs from a fresh one: {name}");
            return new(entry.Summary, Made: false);
        }
        var summary = make();
        _entries[name] = new(body.ControlFlow, guarded, [.. asked], summary);
        return new(summary, Made: true);
    }

    private static bool Holds(Entry entry, ManagedMethodBody body, IReadOnlyDictionary<int, int>? guarded,
        Func<string, bool> isDispatchSite)
    {
        if (!ReferenceEquals(entry.ControlFlow, body.ControlFlow) || !SameGuards(entry.Guarded, guarded)) return false;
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
