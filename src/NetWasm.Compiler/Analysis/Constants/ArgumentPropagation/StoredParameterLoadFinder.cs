// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using System;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// The loads of stored parameters that every caller passes one constant which read only that value, with the
// constants; none when no such parameter is stored or the body is too large to follow its stores.
internal sealed class StoredParameterLoadFinder(IReachingStores argumentStores) : IStoredParameterLoadFinder
{
    private readonly IReachingStores _argumentStores = argumentStores ?? throw new ArgumentNullException(nameof(argumentStores));

    public StoredParameterLoads Find(ManagedMethodBody method, HashSet<ScalarConstant>?[] values, HashSet<int> stored)
    {
        var receiver = method.Method.FirstParameterArgument;
        var known = new ScalarConstant?[values.Length];
        var slots = new HashSet<int>();
        foreach (var argument in stored)
        {
            if (values[argument - receiver] is not { Count: 1 } set) continue;
            known[argument - receiver] = set.Single();
            slots.Add(argument);
        }
        var loads = new HashSet<int>();
        if (slots.Count == 0 || _argumentStores.Resolve(method.ControlFlow.Graph, slots) is not { } reaching) return new(loads, known);
        foreach (var (load, stores) in reaching)
        {
            if (stores is [ReachingStores.Entry]) loads.Add(load);
        }
        return new(loads, known);
    }
}
