// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// What the body does with an object a callee returns, or may have kept, shows once the call is inlined, when the plan is
// made again.
internal sealed class ObjectPassageReader(
    IStackValueTakerFinder takers,
    IObjectConsumerClassifier classifier,
    IParameterUseSummarizer summarizer,
    IOpenedCalleeClassifier opened) : IObjectPassageReader
{
    private readonly IStackValueTakerFinder _takers = takers ?? throw new ArgumentNullException(nameof(takers));
    private readonly IObjectConsumerClassifier _classifier = classifier ?? throw new ArgumentNullException(nameof(classifier));
    private readonly IParameterUseSummarizer _summarizer = summarizer ?? throw new ArgumentNullException(nameof(summarizer));
    private readonly IOpenedCalleeClassifier _opened = opened ?? throw new ArgumentNullException(nameof(opened));

    public ObjectCall? Read(ObjectReplacementMethod method, int load, CliTypeIdentity exactType)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(exactType);
        if (_takers.Find(method.Body.Instructions, method.Entries, load) is not { Index: var consumer } ||
            _classifier.Classify(method, load, consumer, exactType) is not { Kind: ObjectArgumentUseKind.Passed, Call: var call })
        {
            return null;
        }
        if (_summarizer.Summarize(call.Method, call.Argument, exactType) is not null) return call;
        return _opened.Opens(call, exactType) ? call with { Opens = true } : null;
    }
}
