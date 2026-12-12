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

/// <summary>Makes the summarizer the receiver flow uses, over the program's dispatched calls given.</summary>
internal interface IReceiverFlowSummarizerFactory
{
    ReceiverFlowSummarizer Create(Func<string, bool> isDispatchSite);
}

internal sealed class ReceiverFlowSummarizerFactory(
    ICalledMethodResolver calls,
    ITypeOperandResolver typeOperands,
    IFieldRepository fields,
    IDelegateTypeRecognizer delegates,
    IDispatchSiteKeyBuilder siteKeys,
    IRuntimeWrittenFields runtimeFields,
    IReflectionObjectBounds reflectionObjects,
    ITypeIdentityResolver typeIdentities,
    IReceiverFlowInlineArrays inlineArrays) : IReceiverFlowSummarizerFactory
{
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ITypeOperandResolver _typeOperands = typeOperands ?? throw new ArgumentNullException(nameof(typeOperands));
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IDelegateTypeRecognizer _delegates = delegates ?? throw new ArgumentNullException(nameof(delegates));
    private readonly IDispatchSiteKeyBuilder _siteKeys = siteKeys ?? throw new ArgumentNullException(nameof(siteKeys));
    private readonly IRuntimeWrittenFields _runtimeFields = runtimeFields ?? throw new ArgumentNullException(nameof(runtimeFields));
    private readonly IReflectionObjectBounds _reflectionObjects =
        reflectionObjects ?? throw new ArgumentNullException(nameof(reflectionObjects));
    private readonly ITypeIdentityResolver _typeIdentities =
        typeIdentities ?? throw new ArgumentNullException(nameof(typeIdentities));
    private readonly IReceiverFlowInlineArrays _inlineArrays = inlineArrays ?? throw new ArgumentNullException(nameof(inlineArrays));

    public ReceiverFlowSummarizer Create(Func<string, bool> isDispatchSite) =>
        new(_calls, _typeOperands, _fields, _delegates, _siteKeys,
            isDispatchSite ?? throw new ArgumentNullException(nameof(isDispatchSite)), new ReachingStores(StoredSlots.Locals),
            _runtimeFields, _reflectionObjects, _typeIdentities, _inlineArrays);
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
        return ReceiverFlowFingerprint.Of(body.Method.CanonicalName, summary);
    }
}
