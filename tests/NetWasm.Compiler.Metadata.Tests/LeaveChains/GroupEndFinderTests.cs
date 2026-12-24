// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class GroupEndFinderTests
{
    private readonly GroupEndFinder _finder = new();

    [Fact]
    public void ATryAndItsHandlerEndWhereTheGroupDoes()
    {
        var ends = _finder.Find(NestedRegions);

        Assert.Equal(
            new Dictionary<ScopeRange, int> { [new(0, 2)] = 4, [new(2, 4)] = 4, [new(0, 4)] = 5, [new(4, 5)] = 5 },
            ends);
    }

    [Fact]
    public void ATryOfSeveralHandlersEndsWhereTheLastHandlerDoes()
    {
        var ends = _finder.Find([Catch(0, 2, 2, 1), Catch(0, 2, 3, 1)]);

        Assert.Equal(
            new Dictionary<ScopeRange, int> { [new(0, 2)] = 4, [new(2, 3)] = 4, [new(3, 4)] = 4 },
            ends);
    }

    [Fact]
    public void ABodyWithoutRegionsHasNoGroups() =>
        Assert.Empty(_finder.Find([]));
}
