// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

using static EditedMethodFixtures;

public sealed class EvaluatedMethodObstacleFinderTests
{
    [Fact]
    public void AnEditedMethodTheLastCompileRanIsTheObstacle()
    {
        var plain = Method(0x06000001);
        var ran = Method(0x06000002);

        Assert.Equal($"the last compile ran {ran.CanonicalName} for a caller, whose code holds what it returned", Find([ran], plain, ran));
        Assert.Null(Find([ran], plain));
        Assert.Null(Find([], plain, ran));
    }

    [Fact]
    public void NeedsTheMethodsAndTheSet()
    {
        Assert.Throws<ArgumentNullException>("analyzed", () => new EvaluatedMethodObstacleFinder().Find(null!, new HashSet<EntityKey>()));
        Assert.Throws<ArgumentNullException>("evaluated", () => new EvaluatedMethodObstacleFinder().Find(Edited(), null!));
    }

    private static string? Find(MethodInstanceModel[] ran, params MethodInstanceModel[] edited) =>
        new EvaluatedMethodObstacleFinder().Find(Edited([.. edited.Select(static method => Analysis(method))]), ran.Select(static method => method.Definition.Key).ToHashSet());
}
