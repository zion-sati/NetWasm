// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

internal sealed class KeptMethodAnalyzerFactory(IStandaloneMethodAnalysisFactory analyses) : IKeptMethodAnalyzerFactory
{
    private readonly IStandaloneMethodAnalysisFactory _analyses = analyses ?? throw new ArgumentNullException(nameof(analyses));

    public IKeptMethodAnalyzer Create(EarlyCutoffRequest request, ConcurrentDictionary<ManagedCallSiteKey, ManagedCallSite> callSites)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(callSites);
        // Most compiles read no kept body, and then need no analyzer.
        return new KeptMethodAnalyzer(new(() => _analyses.Create(request.Metadata, request.Preparation).Methods), callSites);
    }
}
