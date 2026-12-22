// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class ExceptionScopeFinderTests
{
    private readonly ExceptionScopeFinder _finder = new();

    [Fact]
    public void SortsTheBlocksOuterFirstAndFindsTheScopeAroundEach()
    {
        var scopes = _finder.Find(NestedRegions);

        Assert.Equal(NestedScopes.Ranges, scopes.Ranges);
        Assert.Equal(NestedScopes.Parents, scopes.Parents);
        Assert.Equal(NestedScopes.Depths, scopes.Depths);
    }

    [Fact]
    public void ABlockOfSeveralHandlersIsOneScope()
    {
        var scopes = _finder.Find([Catch(0, 2, 2, 1), Catch(0, 2, 3, 1)]);

        Assert.Equal([new ScopeRange(0, 2), new ScopeRange(2, 3), new ScopeRange(3, 4)], scopes.Ranges);
        Assert.Equal([-1, -1, -1], scopes.Parents);
        Assert.Equal([0, 0, 0], scopes.Depths);
    }

    // Tries that overlap without nesting (invalid IL that validation rejects later) close a scope that does not hold the
    // next as it opens.
    [Fact]
    public void BlocksThatOverlapWithoutNestingAreApart()
    {
        var scopes = _finder.Find([Catch(0, 2, 2, 2), Finally(1, 3, 4, 1)]);

        Assert.Equal([new ScopeRange(0, 2), new ScopeRange(1, 4), new ScopeRange(2, 4), new ScopeRange(4, 5)], scopes.Ranges);
        Assert.Equal([-1, -1, 1, -1], scopes.Parents);
        Assert.Equal([0, 0, 1, 0], scopes.Depths);
    }

    [Fact]
    public void ABodyWithoutRegionsHasNoScopes()
    {
        var scopes = _finder.Find([]);

        Assert.Empty(scopes.Ranges);
        Assert.Empty(scopes.Parents);
        Assert.Empty(scopes.Depths);
    }
}
