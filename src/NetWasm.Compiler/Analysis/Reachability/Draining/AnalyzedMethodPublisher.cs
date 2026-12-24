// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.ManagedCallSites;

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

internal sealed class AnalyzedMethodPublisher(
    IReachableMethodApplier methodApplier,
    IManagedCallSiteLedgerWriter managedCallSites,
    IDependencyPathRunner paths) : IAnalyzedMethodPublisher
{
    private readonly IReachableMethodApplier _methodApplier = methodApplier ?? throw new ArgumentNullException(nameof(methodApplier));
    private readonly IManagedCallSiteLedgerWriter _managedCallSites = managedCallSites ??
        throw new ArgumentNullException(nameof(managedCallSites));
    private readonly IDependencyPathRunner _paths = paths ?? throw new ArgumentNullException(nameof(paths));

    public void Publish(ReachabilitySession session, ReachableMethodAnalysis analysis)
    {
        _paths.Run(session, analysis.Method, (Analysis: analysis, Applier: _methodApplier),
            static (session, state) => state.Applier.Apply(session, state.Analysis));
        _managedCallSites.Write(session.State, analysis.Instructions.CallSites);
    }
}
