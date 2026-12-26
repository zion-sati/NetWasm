// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using Xunit;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class ProgramNumberOrdererTests
{
    // In the numbers' order, each with how it follows the one before; what has the same number stays in the order given.
    [Fact]
    public void ThingsComeInTheOrderOfTheirNumbers()
    {
        (string Name, int Id)[] things = [("twelve", 12), ("three", 3), ("four", 4), ("three again", 3), ("fourteen", 14)];

        var ordered = new ProgramNumberOrderer().Order(things, thing => Numbers.Type(thing.Id));

        Assert.Equal(
            [
                ("three", NumberStep.Apart), ("three again", NumberStep.Same), ("four", NumberStep.Next),
                ("twelve", NumberStep.Apart), ("fourteen", NumberStep.Apart),
            ],
            ordered.Select(thing => (thing.Item.Name, thing.Step)));
    }

    // Things that come in several stretches of rising numbers, an odd count of them included, are ordered as one, and
    // equal numbers keep the order given across stretches.
    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 4 })]
    [InlineData(new[] { 1, 2, 2, 5 })]
    [InlineData(new[] { 5, 6, 7, 1, 6, 9 })]
    [InlineData(new[] { 5, 9, 3, 5, 5, 8, 1, 5 })]
    [InlineData(new[] { 9, 8, 7, 7, 6, 5, 4, 3, 2, 1 })]
    public void StretchesInOrderAreMergedAndEqualNumbersKeepTheirPlaces(int[] ids)
    {
        var ordered = new ProgramNumberOrderer().Order(Enumerable.Range(0, ids.Length), index => Numbers.Type(ids[index]));

        Assert.Equal(Enumerable.Range(0, ids.Length).OrderBy(index => ids[index]), ordered.Select(thing => thing.Item));
    }

    // What is added counts, as the number is the address the code has.
    [Fact]
    public void WhatIsAddedCounts()
    {
        var ordered = new ProgramNumberOrderer().Order([Numbers.Type(8), Numbers.Type(4).Plus(5)], number => number);

        Assert.Equal([(Numbers.Type(8), NumberStep.Apart), (Numbers.Type(4).Plus(5), NumberStep.Next)],
            ordered.Select(number => (number.Item, number.Step)));
    }

    // A site of thousands of targets asks for as many numbers, each a lookup that is recorded, so each is asked for once.
    [Fact]
    public void EachNumberIsAskedForOnceAndHandedOn()
    {
        var asked = new List<int>();

        var ordered = new ProgramNumberOrderer().Order([7, 5, 6], id =>
        {
            asked.Add(id);
            return Numbers.Type(id);
        });

        Assert.Equal([7, 5, 6], asked);
        Assert.Equal([Numbers.Type(5), Numbers.Type(6), Numbers.Type(7)], ordered.Select(thing => thing.Number));
    }

    // The kind does not: a type and the last of another's subtypes are the same type.
    [Fact]
    public void TheKindDoesNotCount()
    {
        var ordered = new ProgramNumberOrderer().Order([Numbers.LastSubtype(8), Numbers.Type(8)], number => number);

        Assert.Equal([NumberStep.Apart, NumberStep.Same], ordered.Select(number => number.Step));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var orderer = new ProgramNumberOrderer();

        Assert.Empty(orderer.Order(Array.Empty<int>(), Numbers.Type));
        Assert.Throws<ArgumentNullException>(() => orderer.Order(null!, (int id) => Numbers.Type(id)));
        Assert.Throws<ArgumentNullException>(() => orderer.Order([1], null!));
    }
}
