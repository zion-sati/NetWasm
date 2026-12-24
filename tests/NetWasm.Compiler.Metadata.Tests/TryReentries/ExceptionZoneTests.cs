// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class ExceptionZoneTests
{
    [Fact]
    public void ARegionHasATryAHandlerAndPerhapsAFilterBeforeTheHandler()
    {
        var filtered = Region(CilExceptionRegionKind.Filter, 1, 2, 7, 3, filter: 5);

        Assert.Equal([Try(1, 3), Handler(7, 10), new(5, 7, ExceptionZoneKind.Filter)], ExceptionZone.AllOf(filtered));
        Assert.Equal([Try(1, 4), Handler(4, 6)], ExceptionZone.AllOf(ReenteringRegions[0]));
        Assert.Null(ExceptionZone.FilterOf(ReenteringRegions[0]));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void HoldsTheOffsetsFromItsStartToBeforeItsEnd(int offset, bool holds) =>
        Assert.Equal(holds, Try(1, 4).Holds(offset));

    [Theory]
    [InlineData(1, 4, true)]
    [InlineData(2, 3, true)]
    [InlineData(0, 3, false)]
    [InlineData(2, 5, false)]
    public void CoversCodeWhollyInIt(int start, int end, bool covers) =>
        Assert.Equal(covers, Try(1, 4).Covers(new(start, end)));

    [Fact]
    public void ItsRangeIsItsBounds() => Assert.Equal(new CodeRange(1, 4), Handler(1, 4).Range);
}
