// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>Told each method body's summary as it is made, from several threads at once, each for its own body.</summary>
internal interface IReceiverFlowSummaryObserver
{
    void Summarized(ManagedMethodBody body, ReceiverFlowSummary summary);
}

/// <summary>A compile that keeps nothing of the summaries.</summary>
internal sealed class IgnoredReceiverFlowSummaries : IReceiverFlowSummaryObserver
{
    public static IgnoredReceiverFlowSummaries Instance { get; } = new();

    private IgnoredReceiverFlowSummaries()
    {
    }

    public void Summarized(ManagedMethodBody body, ReceiverFlowSummary summary)
    {
    }
}

/// <summary>The receiver flow fingerprints a compile took as it summarized each body, by method.</summary>
internal interface IReceiverFlowFingerprintSource
{
    IReadOnlyDictionary<string, InputFingerprint> Fingerprints { get; }
}

/// <summary>
/// Each method's receiver flow fingerprint, taken from the summary the first closure build's engine applied: what the
/// method gave the flow, without summarizing its body again. A method the engine never applied has none here.
/// </summary>
internal sealed class ReceiverFlowSummaryFingerprints : IReceiverFlowSummaryObserver, IReceiverFlowFingerprintSource
{
    private readonly ConcurrentDictionary<string, InputFingerprint> _fingerprints = new(StringComparer.Ordinal);

    public void Summarized(ManagedMethodBody body, ReceiverFlowSummary summary)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(summary);
        var name = body.Method.CanonicalName;
        _fingerprints[name] = ReceiverFlowFingerprint.OfGraph(name, summary);
    }

    public IReadOnlyDictionary<string, InputFingerprint> Fingerprints => _fingerprints;
}
