// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// Each method that has had a call whose targets depend on its receivers. Inlining one would move the call into the caller,
// where the flow's later builds find no admission of its own for it (ClosureReceiverFlow.ByCallSite). An earlier round
// counts, since the inliner inlines the method's IL, not the body a reduction left it.
internal sealed class DispatchingMethodCollector(IReceiverDependentCallClassifier calls) : IDispatchingMethodCollector
{
    private readonly IReceiverDependentCallClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly HashSet<string> _methods = new(StringComparer.Ordinal);

    public IReadOnlySet<string> Collect(ReachableProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        _methods.UnionWith(program.DispatchCallSites.Values.Where(site => _calls.DependsOnReceivers(site.Declaration))
            .Select(static site => site.Caller));
        return _methods;
    }
}
