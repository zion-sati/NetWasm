// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal sealed class CallReachResolver : ICallReachResolver
{
    public int[]?[] Resolve(CallReach reach, ImmutableArray<ConstantCallEvaluation> calls)
    {
        var reached = new int[]?[calls.Length];
        for (var index = 0; index < calls.Length; index++) reached[index] = Resolve(reach, calls[index]);
        return reached;
    }

    private static int[]? Resolve(CallReach reach, ConstantCallEvaluation call)
    {
        if (call.DispatchSite is null)
        {
            var callee = reach.Places.Of(call.Method);
            return callee >= 0 && !reach.Boundary[callee] ? reach.Direct[callee] ??= [callee] : null;
        }
        if (!reach.Sites.TryGetValue(call.DispatchSite, out var site)) return null;
        var key = (site.Targets, call.Arguments.Length);
        if (reach.Arrays.TryGetValue(key, out var callees)) return callees;
        var found = new HashSet<int>();
        var ordered = new List<int>();
        foreach (var target in site.Targets)
        {
            if (target.Method.Signature.ParameterTypes.Length != call.Arguments.Length) continue;
            var callee = reach.Places.Of(target.Method);
            if (callee >= 0 && !reach.Boundary[callee] && found.Add(callee)) ordered.Add(callee);
        }
        reach.Arrays.Add(key, callees = [.. ordered]);
        return callees;
    }
}
