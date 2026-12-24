// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Diagnostics.CodeAnalysis;

namespace NetWasm.Compiler.Analysis;

/// <summary>The analyses the compile's memo holds: what the memoizing analyzer would return for a request.</summary>
internal sealed class ReachableMethodAnalysisLookup(ReachableMethodAnalysisMemo memo) : IReachableMethodAnalysisLookup
{
    private readonly ReachableMethodAnalysisMemo _memo = memo ?? throw new ArgumentNullException(nameof(memo));

    public bool TryGet(ReachableMethodRequest request, [NotNullWhen(true)] out ReachableMethodAnalysis? analysis) =>
        _memo.TryGet(request, out analysis);
}
