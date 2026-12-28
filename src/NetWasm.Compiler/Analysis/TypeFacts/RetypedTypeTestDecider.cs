// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// Another decider's answers, but none from the declared type of a reference that may hold an object that is none of it.
internal sealed class RetypedTypeTestDecider(ITypeTestDecider inner, IRetypedReferenceClassifier retypedReferences) : ITypeTestDecider
{
    private readonly ITypeTestDecider _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IRetypedReferenceClassifier _retypedReferences =
        retypedReferences ?? throw new ArgumentNullException(nameof(retypedReferences));

    public TypeTestAnswer Decide(TypeFact fact, CliTypeIdentity target) =>
        _inner.Decide(fact, target) is var answer && answer != TypeTestAnswer.Unknown && !fact.IsExact &&
        _retypedReferences.MayHoldAnother(fact.Type)
            ? TypeTestAnswer.Unknown
            : answer;
}
