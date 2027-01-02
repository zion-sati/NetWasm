// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal sealed class CallResultReader(
    IFollowedTypeReader types,
    IDelegateInvokeClassifier invokes,
    ILaterAnsweredQueryClassifier queries) : ICallResultReader
{
    private readonly IFollowedTypeReader _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IDelegateInvokeClassifier _invokes = invokes ?? throw new ArgumentNullException(nameof(invokes));
    private readonly ILaterAnsweredQueryClassifier _queries = queries ?? throw new ArgumentNullException(nameof(queries));

    public ValueSource Read(MethodInstanceModel callee, string? site)
    {
        ArgumentNullException.ThrowIfNull(callee);
        if (_types.Read(callee.Signature.ReturnSignatureType) == FollowedType.No) return ValueSource.Unfollowed;
        if (_queries.Classify(callee)) return ValueSource.Any("a query the compiler answers later");
        if (site is not null) return ValueSource.Of(new(ValueNodeKind.Result, site));
        return _invokes.Classify(callee) ? ValueSource.Any("a delegate's result") : ValueSource.Of(ValueNodeKey.Return(callee));
    }
}
