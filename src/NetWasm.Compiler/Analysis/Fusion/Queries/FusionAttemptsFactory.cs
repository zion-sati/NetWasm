// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion.Paths;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

internal sealed class FusionAttemptsFactory(
    Func<ImmutableArray<ImmutableHashSet<int>>, IPassedObjectInliner, IFusionAttempts> compose, IPassedObjectInliner passed, int budget) : IFusionAttemptsFactory
{
    private readonly Func<ImmutableArray<ImmutableHashSet<int>>, IPassedObjectInliner, IFusionAttempts> _compose =
        compose ?? throw new ArgumentNullException(nameof(compose));
    private readonly IPassedObjectInliner _passed = passed ?? throw new ArgumentNullException(nameof(passed));

    public IQueryAttempts Create(ImmutableArray<ImmutableHashSet<int>> owners, long maximumWalk)
    {
        var recorded = new RecordedObjectInliner(_passed, maximumWalk);
        return new QueryAttempts(_compose(owners, recorded), recorded, (owners.Length - 1) * budget);
    }
}
