// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Reachability.Expansion;

internal sealed class IntrinsicTypeRootVerifier(
    IRuntimeIntrinsicTypeRootPlanner runtimeIntrinsicTypeRoots,
    IReachedTypeReader reachedTypes) : IIntrinsicTypeRootVerifier
{
    private readonly IRuntimeIntrinsicTypeRootPlanner _runtimeIntrinsicTypeRoots = runtimeIntrinsicTypeRoots ??
        throw new ArgumentNullException(nameof(runtimeIntrinsicTypeRoots));
    private readonly IReachedTypeReader _reachedTypes = reachedTypes ??
        throw new ArgumentNullException(nameof(reachedTypes));

    public void Verify(ReachabilitySession session, RuntimeIntrinsicTypeRootPlan grown)
    {
        var fresh = _runtimeIntrinsicTypeRoots.Plan(
            session.State.MethodInstances.Values,
            _reachedTypes.Read(session),
            [.. session.TypeHandleSeeds],
            [.. session.State.AllocatedTypes]);
        if (!fresh.RuntimeTypes.SequenceEqual(grown.RuntimeTypes) ||
            !fresh.AllocatedTypes.SequenceEqual(grown.AllocatedTypes) ||
            !fresh.InitializedTypes.SequenceEqual(grown.InitializedTypes) ||
            !fresh.UninitializedObjectTypes.SequenceEqual(grown.UninitializedObjectTypes) ||
            !fresh.StructMarshallingTypes.SequenceEqual(grown.StructMarshallingTypes) ||
            fresh.StructMarshallingFieldNames != grown.StructMarshallingFieldNames ||
            fresh.StructMarshallingConstructors != grown.StructMarshallingConstructors)
        {
            throw new InvalidOperationException(
                "The intrinsic type roots grown across expansions differ from the roots planned afresh.");
        }
    }
}
