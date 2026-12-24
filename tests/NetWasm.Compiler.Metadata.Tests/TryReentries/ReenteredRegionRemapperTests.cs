// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class ReenteredRegionRemapperTests
{
    private readonly ReenteredRegionRemapper _remapper = new();

    private static (int, int, int, int, int?) Bounds(CilExceptionRegion region) =>
        (region.TryOffset, region.TryLength, region.HandlerOffset, region.HandlerLength, region.FilterOffset);

    // The entered try starts after its entry point; the block that ends where it starts ends before the entry point.
    [Fact]
    public void AnEntryPointIsOutsideItsTryAndTheBlockBeforeIt()
    {
        var regions = _remapper.Remap([ReenteringRegions[0], Finally(0, 1, 6, 1)], ReenteringPlan(), ReenteringPlacement());

        Assert.Equal([(2, 10, 12, 4, null), (0, 1, 16, 1, null)], regions.Select(Bounds));
        Assert.Equal([CilExceptionRegionKind.Catch, CilExceptionRegionKind.Finally], regions.Select(region => region.Kind));
    }

    // The outer try encloses the inner, so the inner's entry point is in it; a try nested in both starts after both.
    [Fact]
    public void ABlockHoldsTheEntryPointsOfTheTriesInIt()
    {
        var enclosing = Finally(0, 9, 9, 1);

        var regions = _remapper.Remap([Catch(0, 7, 7, 1), Catch(0, 2, 2, 1), Catch(0, 1, 1, 1), enclosing],
            NestedPlan(), NestedPlacement());

        Assert.Equal([(1, 8, 9, 1, null), (2, 2, 4, 1, null), (2, 1, 3, 1, null), (0, 11, 11, 1, null)], regions.Select(Bounds));
    }

    [Fact]
    public void AFilterMovesWithItsFirstInstruction()
    {
        var region = Assert.Single(_remapper.Remap(
            [Region(CilExceptionRegionKind.Filter, 3, 1, 6, 1, filter: 4)], ReenteringPlan(), ReenteringPlacement()));

        Assert.Equal((11, 1, 16, 1, 12), Bounds(region));
    }
}
