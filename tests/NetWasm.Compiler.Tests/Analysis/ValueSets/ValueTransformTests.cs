// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ValueSets;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets;

public sealed class ValueTransformTests
{
    private static readonly ValueTest IsThree = new(ValueSet.Of(3), ValueSet.Of(3).Complement);

    [Fact]
    public void AnIdentityKeepsEveryValue()
    {
        Assert.Equal(ValueSet.Of(7), ValueTransform.Identity.Apply(ValueSet.Of(7)));
        Assert.Equal(ValueSet.Of(7), ValueTransform.Identity.Before(ValueSet.Of(7)));
    }

    [Theory]
    [InlineData(5, 9, "{4}")]
    [InlineData(-5, 9, "{14}")]
    [InlineData(5, 2, "{others}")]
    [InlineData(-5, 125, "{others}")]
    [InlineData(200, 9, "{others}")]
    [InlineData(-200, 9, "{others}")]
    [InlineData(5, 300, "any")]
    public void ASubtractionMovesAValue(int amount, int value, string expected) =>
        Assert.Equal(expected, ValueTransform.Subtract(amount).Apply(ValueSet.Of(value)).ToString());

    [Fact]
    public void FewerBitsKeepASmallValueAndMayMakeAnyOfAnother()
    {
        Assert.Equal(ValueSet.Below(128), ValueTransform.Narrow.Apply(ValueSet.Below(128)));
        Assert.True(ValueTransform.Narrow.Apply(ValueSet.Of(300)).IsAll);
        // 259 in a byte is 3.
        Assert.Equal("{3, others}", ValueTransform.Narrow.Before(ValueSet.Of(3)).ToString());
        Assert.True(ValueTransform.Narrow.Before(ValueSet.Empty).IsEmpty);
    }

    [Fact]
    public void ATestGivesWhatEachValueMay()
    {
        var test = ValueTransform.Test(IsThree);
        Assert.Equal(ValueSet.Of(1), test.Apply(ValueSet.Of(3)));
        Assert.Equal(ValueSet.Of(0), test.Apply(ValueSet.Of(4)));
        Assert.Equal(ValueSet.Booleans, test.Apply(ValueSet.All));
        Assert.Equal(ValueSet.Of(0), ValueTransform.Test(IsThree.Negated).Apply(ValueSet.Of(3)));
        Assert.True(test.Apply(ValueSet.Empty).IsEmpty);
    }

    // Every value a wanted result can come from is among those Before gives.
    [Theory]
    [InlineData(5)]
    [InlineData(-5)]
    [InlineData(0)]
    [InlineData(127)]
    [InlineData(400)]
    public void BeforeHoldsEveryValueThatGivesAWantedOne(int amount)
    {
        var transform = ValueTransform.Subtract(amount);
        for (var value = -3; value < 135; value++)
        {
            var given = ValueSet.Of(unchecked(value - amount));
            Assert.True(transform.Before(given).Contains(value), $"{value} - {amount}");
            Assert.True(transform.Apply(ValueSet.Of(value)).Contains(unchecked(value - amount)), $"{value} - {amount}");
        }
        Assert.True(transform.Before(ValueSet.Empty).IsEmpty);
    }

    [Fact]
    public void BeforeLeavesOutValuesThatCannotGiveTheWantedOne()
    {
        Assert.False(ValueTransform.Subtract(5).Before(ValueSet.Of(1)).Contains(7));
        Assert.True(ValueTransform.Subtract(5).Before(ValueSet.Of(-1)).Contains(4));
        Assert.False(ValueTransform.Subtract(5).Before(ValueSet.Of(-1)).Contains(6));
        Assert.Equal(ValueSet.Of(3), ValueTransform.Test(IsThree).Before(ValueSet.Of(1)));
        Assert.Equal(ValueSet.Of(3).Complement, ValueTransform.Test(IsThree).Before(ValueSet.Of(0)));
        Assert.True(ValueTransform.Test(IsThree).Before(ValueSet.Of(2)).IsEmpty);
    }

    [Fact]
    public void JoinsTwoSteps()
    {
        var five = ValueTransform.Subtract(5);
        Assert.Equal(five, five.Then(ValueTransform.Identity));
        Assert.Equal(five, ValueTransform.Identity.Then(five));
        Assert.Equal(ValueTransform.Subtract(2), five.Then(ValueTransform.Subtract(-3)));
        Assert.Null(ValueTransform.Subtract(int.MaxValue).Then(ValueTransform.Subtract(1)));
        Assert.Null(ValueTransform.Subtract(int.MinValue).Then(ValueTransform.Subtract(-1)));
        // x - 5 == 3 is x == 8.
        Assert.Equal(ValueSet.Of(1), five.Then(ValueTransform.Test(IsThree))!.Apply(ValueSet.Of(8)));
        var test = ValueTransform.Test(IsThree);
        // (x == 3) == 0 is x != 3; storing the answer in a bool keeps it, and arithmetic on it is not followed.
        var isZero = ValueTransform.Test(new(ValueSet.Of(0), ValueSet.Of(0).Complement));
        Assert.Equal(ValueSet.Of(0), test.Then(isZero)!.Apply(ValueSet.Of(3)));
        Assert.Equal(test, test.Then(ValueTransform.Narrow));
        Assert.Null(test.Then(ValueTransform.Subtract(1)));
    }

    // (byte)(x - 200) is not x - 200, and (byte)(x - 5) + 5 is not x.
    [Theory]
    [InlineData(200)]
    [InlineData(5)]
    public void FewerBitsOfADifferenceAreNotFollowed(int amount) => Assert.Null(ValueTransform.Subtract(amount).Then(ValueTransform.Narrow));

    [Fact]
    public void ADifferenceOfFewerBitsIsFollowed()
    {
        Assert.Equal(ValueTransform.Narrow, ValueTransform.Narrow.Then(ValueTransform.Narrow));
        var both = ValueTransform.Narrow.Then(ValueTransform.Subtract(5))!;
        Assert.Equal(ValueSet.Of(4), both.Apply(ValueSet.Of(9)));
        Assert.True(both.Apply(ValueSet.Of(300)).IsAll);
    }
}
