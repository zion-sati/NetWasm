// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class SuspensionChangeClassifierTests
{
    // Each letter is a place's code, in the order of the states.
    [Theory]
    [InlineData("", "", true)]
    [InlineData("", "ab", true)]
    [InlineData("ab", "ab", true)]
    [InlineData("ab", "abc", true)]
    [InlineData("ab", "ac", true)]
    [InlineData("aa", "aa", true)]
    [InlineData("ab", "acb", false)]
    [InlineData("ab", "cab", false)]
    [InlineData("ab", "ba", false)]
    [InlineData("ab", "ca", false)]
    [InlineData("ab", "bc", false)]
    [InlineData("ab", "a", false)]
    [InlineData("ab", "", false)]
    public void AWaitingCallGoesOnWhereItsPlaceStayed(string before, string now, bool keeps) =>
        Assert.Equal(keeps, new SuspensionChangeClassifier().Keeps(Points(before), Points(now)));

    [Fact]
    public void AWaitingCallCannotGoOnWithOtherValuesOrNumbers()
    {
        var changes = new SuspensionChangeClassifier();
        SuspensionPoint point = new(1, "a", "0 local 0");

        Assert.True(changes.Keeps([point], [point with { Place = "b" }]));
        Assert.False(changes.Keeps([point], [point with { Kept = "0 local 1" }]));
        Assert.False(changes.Keeps([point], [point with { State = 2 }]));
        Assert.False(changes.Keeps([point], [point with { Kept = "0 local 1" }, point]));
    }

    private static ImmutableArray<SuspensionPoint> Points(string places) =>
        [.. places.Select((place, index) => new SuspensionPoint(index + 1, place.ToString(), ""))];
}
