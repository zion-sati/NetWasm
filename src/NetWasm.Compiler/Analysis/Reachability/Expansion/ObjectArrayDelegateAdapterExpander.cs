// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Delegates;

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

// A factory's adapter depends only on the factory, and an adapter added stays, so each expansion plans the adapters
// of the methods reached since the last, by factory name: the closure reaches what they call in the order they are added.
internal sealed class ObjectArrayDelegateAdapterExpander(
    IObjectArrayDelegateAdapterPlanner objectArrayDelegateAdapters,
    bool verifies) : IDelegateAdapterExpander
{
    private readonly IObjectArrayDelegateAdapterPlanner _objectArrayDelegateAdapters = objectArrayDelegateAdapters ??
        throw new ArgumentNullException(nameof(objectArrayDelegateAdapters));

    public void Expand(ReachabilitySession session)
    {
        var reached = session.State.MethodInstanceOrder;
        var newMethods = reached.GetRange(session.AdapterMethodsRead, reached.Count - session.AdapterMethodsRead);
        session.AdapterMethodsRead = reached.Count;
        foreach (var pair in _objectArrayDelegateAdapters.Plan(newMethods)
                     .OrderBy(static pair => pair.Key, StringComparer.Ordinal))
        {
            if (!session.State.ObjectArrayDelegateAdapters.TryAdd(pair.Key, pair.Value))
            {
                continue;
            }
            var plan = pair.Value;
            session.EnqueueGenerated(plan.Target);
            if (plan.IsSupported)
            {
                session.AddAllocatedType(plan.DelegateType);
                session.AddConstructedType(plan.DelegateType);
                session.AddCallable(plan.Target);
            }
        }
        if (verifies && !_objectArrayDelegateAdapters.Plan(session.State.MethodInstances.Values).Keys
                .All(session.State.ObjectArrayDelegateAdapters.ContainsKey))
        {
            throw new InvalidOperationException(
                "The object array delegate adapters planned by delta lack one planned afresh.");
        }
    }
}
