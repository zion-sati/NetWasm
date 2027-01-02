// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static QueryBodies;

// Bodies that make the objects named, each at the line of its query: 1 or 2. Those that stay are given by their place.
public sealed class BroughtObjectPromiseReaderTests
{
    private static readonly ImmutableArray<ImmutableHashSet<int>> Owners = [[1], [2]];
    private readonly Made _made = new();

    private bool[] Promises(string body, string opened, params int[] staying) =>
        [.. new BroughtObjectPromiseReader(_made, new Arranger(null), new Staying(staying)).Read(_made.By(body), _made.By(opened), Owners)];

    [Fact]
    public void CallsThatBroughtNoObjectPromiseNothing() => Assert.False(Promises("1a", "1a")[0]);

    [Fact]
    public void AnObjectThatStaysRulesItsQueryOut()
    {
        Assert.Equal([true, true], Promises("", "1a 2a"));
        Assert.Equal([false, true], Promises("", "1a 2a", 0));
        Assert.Equal([true, false], Promises("", "1a 2a", 1));
    }

    // Every class the calls brought has to go for a gain.
    [Fact]
    public void OneClassThatStaysIsEnough() => Assert.False(Promises("", "1a 1b", 1)[0]);

    // As many of a class may stay as the body made before, and one the calls did not bring may stay whatever comes of it.
    [Theory]
    [InlineData("1a", "1a 1a", new[] { 0 }, true)]
    [InlineData("1a", "1a 1a", new[] { 0, 1 }, false)]
    [InlineData("1b", "1a 1b", new[] { 1 }, true)]
    public void WhatTheBodyMadeBeforeMayStay(string body, string opened, int[] staying, bool promises) =>
        Assert.Equal(promises, Promises(body, opened, staying)[0]);

    // An object made by its constructor alone has uses to follow.
    [Fact]
    public void ABoxedValueMayGo()
    {
        var opened = Lined(new CilBuilder().Op(CilOperation.Box).Return(), 0);
        var reader = new BroughtObjectPromiseReader(new Boxes(opened), new Arranger(null), new Staying([0]));

        Assert.Equal([true, false], reader.Read(Lined(new CilBuilder().Return(), 0), opened, Owners));
    }

    [Fact]
    public void TheObjectsAreFollowedOnceTheCodeIsArranged()
    {
        var reader = new BroughtObjectPromiseReader(_made, new Arranger(_made.By("2a")), new Staying([]));

        Assert.Equal([false, true], reader.Read(_made.By(""), _made.By("1a"), Owners));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (arranger, staying) = (new Arranger(null), new Staying([]));
        var reader = new BroughtObjectPromiseReader(_made, arranger, staying);

        Assert.Throws<ArgumentNullException>("made", () => new BroughtObjectPromiseReader(null!, arranger, staying));
        Assert.Throws<ArgumentNullException>("arranging", () => new BroughtObjectPromiseReader(_made, null!, staying));
        Assert.Throws<ArgumentNullException>("staying", () => new BroughtObjectPromiseReader(_made, arranger, null!));
        Assert.Throws<ArgumentNullException>("body", () => reader.Read(null!, _made.By(""), Owners));
        Assert.Throws<ArgumentNullException>("opened", () => reader.Read(_made.By(""), null!, Owners));
    }

    private sealed class Arranger(CilMethodBody? arranged) : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => arranged ?? body;
    }

    private sealed class Staying(int[] staying) : IStayingObjectReader
    {
        public IReadOnlyList<int> Read(CilMethodBody body, IReadOnlyList<int> constructions) => [.. constructions.Except(staying)];
    }

    private sealed class Boxes(CilMethodBody opened) : IMadeObjectReader
    {
        public ImmutableArray<MadeObject> Read(CilMethodBody body) => body == opened ? [new(0, 1, "a")] : [];
    }
}
