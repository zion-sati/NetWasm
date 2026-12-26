// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// Another answer may take the place of a query's body later, the compiler's own code that of an intrinsic's, wherever the call
// would dispatch to, and a delegate runs what it was made with: these may always end.
internal sealed class CallEndReader(
    IDelegateInvokeClassifier invokes,
    ILaterAnsweredQueryClassifier queries,
    IRuntimeIntrinsicRegistry intrinsics) : ICallEndReader
{
    private readonly IDelegateInvokeClassifier _invokes = invokes ?? throw new ArgumentNullException(nameof(invokes));
    private readonly ILaterAnsweredQueryClassifier _queries = queries ?? throw new ArgumentNullException(nameof(queries));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public ValueSource? Read(MethodInstanceModel callee, string? site)
    {
        ArgumentNullException.ThrowIfNull(callee);
        if (_invokes.Classify(callee) || _queries.Classify(callee) || _intrinsics.TryGetIntrinsic(callee.Definition.Key, out _)) return null;
        return ValueSource.Of(site is null ? ValueNodeKey.End(callee) : ValueNodeKey.End(site));
    }
}
