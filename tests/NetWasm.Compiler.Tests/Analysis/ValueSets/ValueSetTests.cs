// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

public sealed class ValueSetTests
{
    [Fact]
    public void TellsSmallValuesApartAndKeepsTheRestAsOne()
    {
        var set = ValueSet.Of(0).Union(ValueSet.Of(127)).Union(ValueSet.Of(5));
        Assert.True(set.Contains(0) && set.Contains(5) && set.Contains(127));
        Assert.False(set.Contains(1) || set.Contains(128) || set.Contains(-1));
        Assert.True(ValueSet.Of(128).Contains(-7));
        Assert.Equal(ValueSet.Of(128), ValueSet.Of(-1));
    }

    [Fact]
    public void KnowsNothingFromEverything()
    {
        Assert.True(ValueSet.Empty.IsEmpty);
        Assert.False(ValueSet.Of(3).IsEmpty || ValueSet.Of(-3).IsEmpty);
        Assert.True(ValueSet.All.IsAll);
        Assert.False(ValueSet.All.Except(ValueSet.Of(3)).IsAll || ValueSet.All.Except(ValueSet.Of(-3)).IsAll);
        Assert.Equal(ValueSet.Of(0).Union(ValueSet.Of(1)), ValueSet.Booleans);
    }

    [Fact]
    public void CombinesSets()
    {
        var some = ValueSet.Below(4);
        Assert.Equal(some, ValueSet.Of(0).Union(ValueSet.Of(1)).Union(ValueSet.Of(2)).Union(ValueSet.Of(3)));
        Assert.Equal(ValueSet.Of(3), some.Except(ValueSet.Below(3)));
        Assert.Equal(ValueSet.All, some.Union(some.Complement));
        Assert.True(some.Meets(ValueSet.Of(3)));
        Assert.False(some.Meets(ValueSet.Of(4)) || some.Meets(ValueSet.Of(-1)));
        Assert.True(ValueSet.Of(-1).Meets(ValueSet.Of(500)));
    }

    [Theory]
    [InlineData(-5, "{}")]
    [InlineData(0, "{}")]
    [InlineData(1, "{0}")]
    [InlineData(127, "{0-126}")]
    [InlineData(128, "{0-127}")]
    [InlineData(500, "{0-127}")]
    public void CountsUpToALimit(int limit, string expected) => Assert.Equal(expected, ValueSet.Below(limit).ToString());

    [Fact]
    public void PrintsRunsAndWhetherOthersBelong()
    {
        Assert.Equal("any", ValueSet.All.ToString());
        Assert.Equal("{2, 4-6, others}", ValueSet.Of(2).Union(ValueSet.Below(7).Except(ValueSet.Below(4))).Union(ValueSet.Of(-1)).ToString());
    }
}
