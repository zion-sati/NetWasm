// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

/// <summary>What one method body gives the receiver flow, as its fingerprint (see ReceiverFlowFingerprint).</summary>
internal interface IReceiverFlowFingerprinter
{
    // The body's summary against the program's dispatched calls (by site key), fingerprinted.
    InputFingerprint Fingerprint(ManagedMethodBody body, Func<string, bool> isDispatchSite);
}

/// <summary>
/// Summarizes a body as the receiver flow does, over the same services, and fingerprints the summary: a full compile
/// fingerprints every analyzed method against its settled program, and the early cutoff an edited method against the
/// calls it planned for it, so the two agree exactly when the method gives the flow the same graph.
/// </summary>
internal sealed class ReceiverFlowFingerprinter(IReceiverFlowSummarizerFactory summarizers) : IReceiverFlowFingerprinter
{
    private readonly IReceiverFlowSummarizerFactory _summarizers =
        summarizers ?? throw new ArgumentNullException(nameof(summarizers));

    public InputFingerprint Fingerprint(ManagedMethodBody body, Func<string, bool> isDispatchSite)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(isDispatchSite);
        var summary = _summarizers.Create(isDispatchSite).Summarize(body);
        return ReceiverFlowFingerprint.OfGraph(body.Method.CanonicalName, summary);
    }
}
