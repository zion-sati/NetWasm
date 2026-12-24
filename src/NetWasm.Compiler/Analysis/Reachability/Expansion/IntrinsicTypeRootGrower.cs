// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal sealed class IntrinsicTypeRootGrower(
    IRuntimeIntrinsicTypeRootPlanner runtimeIntrinsicTypeRoots,
    IReachedTypeReader reachedTypes) : IIntrinsicTypeRootGrower
{
    private readonly IRuntimeIntrinsicTypeRootPlanner _runtimeIntrinsicTypeRoots = runtimeIntrinsicTypeRoots ??
        throw new ArgumentNullException(nameof(runtimeIntrinsicTypeRoots));
    private readonly IReachedTypeReader _reachedTypes = reachedTypes ??
        throw new ArgumentNullException(nameof(reachedTypes));

    public RuntimeIntrinsicTypeRootPlan Grow(ReachabilitySession session, RuntimeIntrinsicTypeRoots known)
    {
        var reached = session.State.MethodInstanceOrder;
        if (reached.Count != session.State.MethodInstances.Count)
        {
            throw new InvalidOperationException("The order of the methods reached has lost track of them.");
        }
        var newMethods = reached.GetRange(known.MethodsRead, reached.Count - known.MethodsRead);
        known.MethodsRead = reached.Count;
        return _runtimeIntrinsicTypeRoots.Plan(
            newMethods,
            _reachedTypes.Read(session),
            session.TypeHandleSeeds,
            session.State.AllocatedTypes,
            known);
    }
}
