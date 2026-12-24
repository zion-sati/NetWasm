// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds.ArrayIndexBoundsFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds;

// The analysis composed of its actors answers over a real guarded body.
public sealed class ArrayIndexBoundsAnalysisFactoryTests
{
    [Fact]
    public void TheComposedAnalysisBoundsTheIndexWhereTheBranchHoldsAndNowhereElse()
    {
        var flow = Guarded(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 6);

        var bounds = ArrayIndexBoundsAnalysisFactory.Create(new NoEffects()).BoundsAt(flow, new HashSet<int> { 0, 5, 6 });

        Assert.Empty(bounds[0]);
        Assert.Equal([ArgumentBound], bounds[5]);
        Assert.Empty(bounds[6]);
    }

    [Fact]
    public void RejectsMissingStackEffects() =>
        Assert.Throws<ArgumentNullException>(() => ArrayIndexBoundsAnalysisFactory.Create(null!));

    // The body asks only for the effects of the instructions the reader follows itself; none needs the resolver.
    private sealed class NoEffects : IStackEffectResolver
    {
        public (int Pops, int Pushes)? Resolve(CilInstruction instruction) => null;
    }
}
