// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReceiverFlow;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class ReceiverNumberSetTests
{
    [Fact]
    public void AnEmptySetHoldsNothing()
    {
        var set = new ReceiverNumberSet();

        Assert.Equal(0, set.Count);
        Assert.False(set.Contains(0));
        Assert.Empty(set.Numbers());
    }

    [Fact]
    public void RejectsANegativeNumber()
    {
        var set = new ReceiverNumberSet();

        Assert.Throws<ArgumentOutOfRangeException>(() => set.Contains(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.Add(-1));
    }

    // A number is gained once, whether the set holds it listed or as a bit.
    [Theory]
    [InlineData(0)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(40_000)]
    public void ANumberIsGainedOnce(int number)
    {
        var set = new ReceiverNumberSet();

        Assert.True(set.Add(number));
        Assert.False(set.Add(number));

        Assert.Equal(1, set.Count);
        Assert.True(set.Contains(number));
        Assert.False(set.Contains(number + 1));
        Assert.Equal([number], set.Numbers());
    }

    // A call that dispatches for a whole list gains its receivers in their order: the set holds every one of them and
    // no other, through its change from listed numbers to bits and each time its bits grow.
    [Fact]
    public void EveryReceiverOfAListIsHeldAsTheListGrows()
    {
        var set = new ReceiverNumberSet();

        for (var number = 0; number < 40_000; number++)
        {
            Assert.True(set.Add(number));
            Assert.True(set.Contains(number));
            Assert.False(set.Contains(number + 1));
        }

        Assert.Equal(40_000, set.Count);
        Assert.Equal(Enumerable.Range(0, 40_000), set.Numbers().Order());
    }

    // A few receivers far apart in a long list stay listed, and those that follow them are still told apart once the
    // set holds enough for bits.
    [Fact]
    public void NumbersFarApartAreKeptThroughTheChangeToBits()
    {
        var set = new ReceiverNumberSet();
        int[] sparse = [39_999, 7, 12_345, 64, 127];
        foreach (var number in sparse) Assert.True(set.Add(number));
        Assert.Equal(sparse.Order(), set.Numbers().Order());

        var expected = new SortedSet<int>(sparse);
        for (var number = 1; number < 40_000; number += 3)
        {
            Assert.Equal(expected.Add(number), set.Add(number));
        }

        Assert.Equal(expected.Count, set.Count);
        Assert.Equal(expected, set.Numbers().Order());
        Assert.False(set.Contains(0));
        Assert.False(set.Contains(40_000));
    }

    // The numbers one set has and another lacks, ascending, whichever of the two are listed or bits and however far
    // each reaches; the other may gain each number as it is given.
    [Theory]
    [InlineData(new[] { 39_999, 64, 7 }, new[] { 64 })]
    [InlineData(new[] { 39_999, 64, 7 }, new int[0])]
    [InlineData(new int[0], new[] { 3 })]
    [InlineData(new[] { 0, 1, 2, 63, 64, 65, 130 }, new[] { 1, 64 })]
    [InlineData(new[] { 0, 1, 2, 63, 64, 65, 130 }, new[] { 2, 20_000 })]
    [InlineData(new[] { 39_999, 7 }, new[] { 0, 1, 2, 7 })]
    public void GivesTheNumbersAnotherSetLacksInOrder(int[] held, int[] known)
    {
        var set = new ReceiverNumberSet();
        foreach (var number in held) set.Add(number);
        var other = new ReceiverNumberSet();
        foreach (var number in known) other.Add(number);

        var given = new List<int>();
        foreach (var number in set.Beyond(other))
        {
            given.Add(number);
            Assert.True(other.Add(number));
        }

        Assert.Equal(held.Except(known).Order(), given);
        Assert.Empty(set.Beyond(other));
        Assert.Throws<ArgumentNullException>(() => set.Beyond(null!));
    }
}
