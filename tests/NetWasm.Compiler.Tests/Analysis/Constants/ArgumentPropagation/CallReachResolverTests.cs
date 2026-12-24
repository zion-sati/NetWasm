// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class CallReachResolverTests
{
    [Fact]
    public void ReachesADirectCallsMethodAndAListedSitesTargetsOfTheSameArityOnce()
    {
        var first = Static(1, CliValueKind.I4);
        var second = Static(2, CliValueKind.I4);
        var open = Static(3, CliValueKind.I4);
        var wide = Static(4, CliValueKind.I4, CliValueKind.I4);
        var stranger = Static(5, CliValueKind.I4);
        var places = Places(first, second, open, wide);
        var sites = Sites(Site(1, first, first, second, second, open, wide, stranger));
        var site = sites.Keys.Single();
        var reach = new CallReach(places, [false, false, true, false], sites);
        var resolver = new CallReachResolver();

        var reached = resolver.Resolve(reach,
        [
            Call(first, Int(1)), Call(open, Int(1)), Call(stranger, Int(1)),
            Call(first, Int(1)) with { DispatchSite = site },
            Call(first, Int(2)) with { DispatchSite = site },
            Call(first, Int(1)) with { DispatchSite = "Caller@000000ff" },
        ]);

        Assert.Equal([0], reached[0]!);
        Assert.Null(reached[1]);
        Assert.Null(reached[2]);
        Assert.Equal([0, 1], reached[3]!);
        Assert.Same(reached[3], reached[4]);
        Assert.Null(reached[5]);
        Assert.Same(reached[0], resolver.Resolve(reach, [Call(first, Int(3))])[0]);
    }
}
