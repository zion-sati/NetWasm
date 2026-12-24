// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

// The answer a comparison of two known types gives (ClosedTypeComparisonRewriter, TypeComparisonSiteFinder).
internal sealed class ReferenceComparisonFactReader(IPureReferenceComparisonClassifier comparisons) : ICalleeFactReader
{
    private readonly IPureReferenceComparisonClassifier _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));

    public string? Read(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        return _comparisons.Classify(method)?.ToString();
    }
}
