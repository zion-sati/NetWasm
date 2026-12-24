// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class ChainedRegionRemapperTests
{
    private readonly ChainedRegionRemapper _remapper = new();

    [Fact]
    public void AScopeEndsAfterTheLeavesAddedAtItsEndForItselfAndTheScopesWithinIt()
    {
        var regions = _remapper.Remap(NestedRegions, NestedPlan(), NestedPlacement());

        var inner = regions[0];
        var outer = regions[1];
        Assert.Equal((0, 2, 2, 2), (inner.TryOffset, inner.TryLength, inner.HandlerOffset, inner.HandlerLength));
        // The added leave is in the outer try and outside the inner try and its handler.
        Assert.Equal((0, 5, 5, 1), (outer.TryOffset, outer.TryLength, outer.HandlerOffset, outer.HandlerLength));
    }

    [Fact]
    public void AFilterMovesWithTheInstructionsAroundIt()
    {
        var filtered = new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 2, 2, 2, null, 4);

        var regions = _remapper.Remap([filtered, NestedRegions[1]], NestedPlan(), NestedPlacement());

        Assert.Equal(5, regions[0].FilterOffset);
        Assert.Equal((0, 2, 2, 2), (regions[0].TryOffset, regions[0].TryLength, regions[0].HandlerOffset, regions[0].HandlerLength));
    }

    [Fact]
    public void ARegionWithoutAFilterHasNone() =>
        Assert.All(_remapper.Remap(NestedRegions, NestedPlan(), NestedPlacement()), region => Assert.Null(region.FilterOffset));

    [Fact]
    public void KeepsTheKindAndTheCatchTypeOfEachRegion()
    {
        var regions = _remapper.Remap(NestedRegions, NestedPlan(), NestedPlacement());

        Assert.Equal([CilExceptionRegionKind.Catch, CilExceptionRegionKind.Finally], regions.Select(region => region.Kind));
    }
}
