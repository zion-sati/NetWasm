// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;

namespace NetWasm.Compiler.Pipeline.KeptPrograms;

/// <summary>
/// Analyzes a method the last compile analyzed, whose body only this compile asks for: as it is written, or the body
/// that compile's analysis rewrote. Either way it is the body that compile had: what an analysis of one body reads is
/// the same, since an edit that changes it is an obstacle.
/// </summary>
internal sealed class KeptMethodAnalyzer(Lazy<IReachableMethodAnalyzer> methods, ConcurrentDictionary<ManagedCallSiteKey, ManagedCallSite> callSites)
    : IKeptMethodAnalyzer
{
    private readonly Lazy<IReachableMethodAnalyzer> _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly ConcurrentDictionary<ManagedCallSiteKey, ManagedCallSite> _callSites = callSites ?? throw new ArgumentNullException(nameof(callSites));
    // Several workers ask at once, and an analyzer serves one.
    private readonly Lock _gate = new();

    public ValidatedControlFlowGraph Analyze(MethodInstanceModel method, CilMethodBody? rewritten)
    {
        ArgumentNullException.ThrowIfNull(method);
        ReachableMethodAnalysis found;
        lock (_gate) found = _methods.Value.Analyze(new(method) { RewrittenBody = rewritten, IsSettled = rewritten is not null });
        // The calls behind a comparison with typeof count too: the program may have them, and only it knows.
        foreach (var site in found.TypeSwitchGroups.SelectMany(static group => group.Instructions.CallSites).Concat(found.Instructions.CallSites))
            _callSites.TryAdd(site.Key, site);
        return found.Body.ControlFlow;
    }
}
