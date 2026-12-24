// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection;

// One method's effects with every other method's as known, iterated until its own stop growing (a method may call
// itself), and the methods whose effects they were read from.
internal sealed class ManagedByRefMethodSummarizer(
    IByRefArgumentFinder arguments,
    IByRefBodyAnalyzer bodyAnalyzer) : IManagedByRefMethodSummarizer
{
    private readonly IByRefArgumentFinder _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IByRefBodyAnalyzer _bodyAnalyzer = bodyAnalyzer ?? throw new ArgumentNullException(nameof(bodyAnalyzer));

    public ManagedByRefMethodSummary Summarize(ManagedByRefMethodSummaryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var candidates = _arguments.Find(request.Method);
        if (candidates.IsEmpty) return new(ManagedByRefMethodEffects.Empty, []);
        var effects = new KnownByRefEffects(request.Identity, request.Methods, request.Effects);
        var callees = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            var found = _bodyAnalyzer.Analyze(new(request.Identity, request.Method, candidates, effects,
                request.Methods, request.DirectMethods, request.DispatchCallSites));
            callees.UnionWith(found.Callees);
            var combined = effects.Own.Union(found.Effects);
            if (combined == effects.Own) break;
            effects.Own = combined;
        }
        return new(effects.Own, [.. callees.Order(StringComparer.Ordinal)]);
    }
}
