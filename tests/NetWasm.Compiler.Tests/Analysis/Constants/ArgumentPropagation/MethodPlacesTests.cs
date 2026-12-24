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

public sealed class MethodPlacesTests
{
    [Fact]
    public void GivesEachKnownMethodItsPlaceAndRemembersIt()
    {
        var first = Static(1);
        var second = Static(2);
        var stranger = Static(3);
        var places = Places(first, second);

        Assert.True(places.TryFind(second.CanonicalName, out var place));
        Assert.Equal(1, place);
        Assert.False(places.TryFind(stranger.CanonicalName, out _));
        Assert.Equal(0, places.Of(first));
        Assert.Equal(0, places.Of(first));
        Assert.Equal(-1, places.Of(stranger));
        Assert.Equal(-1, places.Of(stranger));

        ImmutableArray<DispatchTargetModel> targets = [Target(second), Target(stranger), Target(first)];
        var found = places.Of(targets);

        Assert.Equal([1, 0], found);
        Assert.Same(found, places.Of(targets));
    }
}
