// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.Continuations;
using static NetWasm.Compiler.GarbageCollection.Tests.Continuations.ContinuationFixtures;

namespace NetWasm.Compiler.GarbageCollection.Tests.Continuations;

// The regions whose try holds each origin, innermost first.
public sealed class TryChainFinderTests
{
    private readonly TryChainFinder _finder = new();

    [Fact]
    public void ListsTheTriesThatHoldAnOriginShortestThenLatestStartThenDeclarationOrder()
    {
        var chains = _finder.Find(
            [Catch(0, 10, 20, 1), Catch(4, 3, 21, 1), Catch(2, 3, 22, 1), Catch(4, 3, 23, 1)],
            new HashSet<int> { 4, 0, 6, 9, 10 });

        Assert.Equal([0], chains[0]);
        Assert.Equal([1, 3, 2, 0], chains[4]);
        Assert.Equal([1, 3, 0], chains[6]);
        Assert.Equal([0], chains[9]);
        Assert.Empty(chains[10]);
        Assert.Equal(5, chains.Count);
    }

    [Fact]
    public void AnOriginBeforeEveryTryOrWithoutRegionsHasAnEmptyChain()
    {
        Assert.Empty(_finder.Find([Catch(3, 2, 5, 1)], new HashSet<int> { 1 })[1]);
        Assert.Empty(_finder.Find([], new HashSet<int> { 1 })[1]);
    }

    [Fact]
    public void RejectsMissingOrigins() => Assert.Throws<ArgumentNullException>("origins", () => _finder.Find([], null!));
}
