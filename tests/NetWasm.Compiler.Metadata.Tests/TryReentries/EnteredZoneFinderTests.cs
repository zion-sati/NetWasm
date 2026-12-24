// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class EnteredZoneFinderTests
{
    // try { try { 0 } catch { 1 } 2 } finally { 3 }: the inner try and its handler are in the outer try.
    private static readonly ImmutableArray<CilExceptionRegion> Regions = [Catch(0, 1, 1, 1), Finally(0, 3, 3, 1)];

    private static readonly ExceptionZoneNesting Nesting = new(
        [[Try(0, 1)], [Handler(1, 2)], [Try(0, 3)], [Handler(3, 4)]],
        [2, 2, -1, -1],
        new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 2, [3] = 3, [4] = -1 });

    private readonly EnteredZoneFinder _finder = new();

    public static TheoryData<int, int, int[]> Transfers() => new()
    {
        { 4, 0, [0, 2] },
        { 1, 0, [0] },
        { 2, 0, [0] },
        { 0, 2, [] },
        { 0, 4, [] },
        { 0, 3, [3] },
    };

    [Theory]
    [MemberData(nameof(Transfers))]
    public void FindsTheZonesAroundTheTargetUpToTheFirstAroundTheSource(int offset, int target, int[] entered)
    {
        var expected = entered.Select(range => Nesting.Zones[range][0]).ToHashSet();

        Assert.Equal(expected, _finder.Find(Regions, Nesting, offset, target).ToHashSet());
        Assert.Equal(expected, _finder.Find(Regions, null, offset, target).ToHashSet());
    }

    // Offset 7 starts no instruction, so the nesting does not know it.
    [Fact]
    public void ScansForATargetWhereNoInstructionStarts()
    {
        var filtered = Region(CilExceptionRegionKind.Filter, 0, 3, 8, 1, filter: 6);

        Assert.Equal([new(6, 8, ExceptionZoneKind.Filter)], _finder.Find([filtered, filtered], Nesting, 0, 7));
    }
}
