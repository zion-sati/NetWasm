// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;

namespace NetWasm.Compiler.Analysis;

/// <summary>Analyses known before a request is run: what analyzing it again would return.</summary>
internal interface IReachableMethodAnalysisLookup
{
    bool TryGet(ReachableMethodRequest request, [NotNullWhen(true)] out ReachableMethodAnalysis? analysis);
}

/// <summary>No analysis is known in advance: every request is run.</summary>
internal sealed class NoKnownReachableMethodAnalyses : IReachableMethodAnalysisLookup
{
    internal static readonly NoKnownReachableMethodAnalyses Instance = new();

    private NoKnownReachableMethodAnalyses()
    {
    }

    public bool TryGet(ReachableMethodRequest request, [NotNullWhen(true)] out ReachableMethodAnalysis? analysis)
    {
        analysis = null;
        return false;
    }
}
