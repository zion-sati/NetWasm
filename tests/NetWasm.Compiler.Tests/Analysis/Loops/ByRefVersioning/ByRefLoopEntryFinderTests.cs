// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

public sealed class ByRefLoopEntryFinderTests
{
    // A loop from 3 to 8 with its condition at 6: the jump at 2 enters it, other ways in must reach the condition, and a
    // branch back inside it short of its own back edge belongs to a loop it holds.
    [Theory]
    [InlineData(new[] { 6, 2, 3, 8 }, new int[0], 0)]
    [InlineData(new[] { 6, 2, 3, 8, 6, 0, 4, 7 }, new[] { 0 }, 1)]
    [InlineData(new[] { 3, 8, 4, 7, 6, 5 }, new int[0], 1)]
    public void FindsTheOtherWaysIntoALoopAndTheLoopsItHolds(int[] branches, int[] entries, int nested)
    {
        var found = new ByRefLoopEntryFinder().Find(Sorted(branches), head: 3, condition: 6, back: 8);

        Assert.NotNull(found);
        Assert.Equal(entries, found.Value.Entries);
        Assert.Equal(nested, found.Value.Nested.Count);
    }

    [Fact]
    public void RefusesAWayIntoTheLoopThatMissesItsCondition() =>
        Assert.Null(new ByRefLoopEntryFinder().Find(Sorted([4, 0]), head: 3, condition: 6, back: 8));

    private static (int Target, int Source)[] Sorted(int[] pairs) =>
        [.. pairs.Chunk(2).Select(static pair => (Target: pair[0], Source: pair[1])).OrderBy(static branch => branch.Target)];
}
