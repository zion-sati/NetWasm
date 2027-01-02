// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class EditedFlowCallPairer : IEditedFlowCallPairer
{
    // A call dispatched by receiver flow has the targets of the receivers other methods bring it, which a method
    // analyzed alone cannot know. The contributions cover what each method gives the flow, so every edited method
    // gave the flow what it gave before, every call's targets are the last compile's, and each edited method's calls
    // pair, in offset order, with the calls the last compile planned for it (its contribution lists them). They do not
    // pair with a different number of calls, as where the last compile found that nothing implements one and dispatched it no
    // more, or a call to a different declaration, which only kept inputs another process changed have: the flow fingerprint
    // compared before covers the calls and their declarations in order.
    public CutoffFinding<EditedFlowCalls> Pair(EditedMethods analyzed, IReadOnlyDictionary<string, MethodContributionRecord> previous,
        CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(analyzed);
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(preparation);
        if (preparation.OptimizationSettings.ReceiverFlowDispatch == ReceiverFlowDispatchPolicy.NoCall) return new EditedFlowCalls([]);
        var plannedByCaller = analyzed.Sites.DispatchCallSites.Values
            .GroupBy(static site => site.Caller, StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group.OrderBy(static site => site.IlOffset).ToArray(),
                StringComparer.Ordinal);
        var pairs = ImmutableArray.CreateBuilder<EditedFlowCall>();
        foreach (var method in analyzed.Methods)
        {
            var name = method.Method.CanonicalName;
            var planned = plannedByCaller.GetValueOrDefault(name, []);
            // Every edited method has a record of the last compile's: the contributions compared before.
            var before = previous[name].FlowSites;
            if (planned.Length != before.Length)
                return Blocked($"{name} has {planned.Length} dispatched calls, where the last compile had {before.Length}");
            for (var index = 0; index < planned.Length; index++)
            {
                if (planned[index].Declaration.CanonicalName != before[index].Declaration)
                    return Blocked($"{name}'s dispatched call {index} calls {planned[index].Declaration.CanonicalName}, " +
                        $"where the last compile's called {before[index].Declaration}");
                if (!FlowDispatched(preparation, planned[index])) continue;
                // The message of an audited call names where it is.
                if (preparation.ReceiverFlowAuditFailure is not null && planned[index].IlOffset != before[index].Offset)
                    return Blocked($"{name}'s audited call {index} moved");
                pairs.Add(new(planned[index], $"{name}@{before[index].Offset:x8}"));
            }
        }
        return new EditedFlowCalls(pairs.ToImmutable());
    }

    // Whether receiver flow dispatches the call (the site keeps no receiver bound: a call constrained to a value type
    // counts as dispatched by flow here, which only declines more edits).
    private static bool FlowDispatched(CompilationPreparation preparation, DispatchCallSiteModel site) =>
        ReceiverFlowDispatchGate.Gates(preparation.OptimizationSettings.ReceiverFlowDispatch,
            CilOperation.CallVirtual, site.Declaration, receiverBound: null);

    private static CutoffFinding<EditedFlowCalls> Blocked(string obstacle) => CutoffFinding<EditedFlowCalls>.Blocked(obstacle);
}
