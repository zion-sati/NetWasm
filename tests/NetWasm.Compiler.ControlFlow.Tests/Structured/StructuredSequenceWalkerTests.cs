// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow.Structured;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structured;

// The sequences a structured region holds, by index, as a walk reads them: asking a region for a body it does not
// have fails, and a leaf holds none.
public sealed class StructuredSequenceWalkerTests
{
    private static readonly StructuredBlockOccurrence Condition = new(new(0), StructuredBlockRole.Owner);
    private static readonly StructuredSequence Body = new([new StructuredCode(Condition)]);

    public static TheoryData<string> Containers => [.. Regions.Keys];

    private static Dictionary<string, StructuredRegion> Regions { get; } = new()
    {
        ["if"] = new StructuredIf(Condition, Body, Body),
        ["loop"] = new StructuredLoop(Condition, true, Body, Body, Body),
        ["post-test loop"] = new StructuredPostTestLoop(Body, Condition, true, Body, Body),
        ["labeled block"] = new StructuredLabeledBlock(new(1), Body),
        ["labeled loop"] = new StructuredLabeledLoop(new(1), Body),
        ["dispatcher"] = new StructuredDispatcher(null, [], [new(new(1), Body)]),
        ["sequence"] = Body,
    };

    [Theory]
    [MemberData(nameof(Containers))]
    public void AskingForABodyPastTheLastFails(string container)
    {
        var region = Regions[container];
        var bodies = new Bodies();
        var count = bodies.Count(region);

        for (var index = 0; index < count; index++)
        {
            Assert.Same(Body, bodies.Of(region, index));
        }
        // A dispatcher's exits are an array, which checks the index itself.
        if (region is StructuredDispatcher)
            Assert.Throws<IndexOutOfRangeException>(() => bodies.Of(region, count));
        else
            Assert.Throws<ArgumentOutOfRangeException>(() => bodies.Of(region, count));
    }

    [Fact]
    public void ALeafHoldsNoBody()
    {
        var bodies = new Bodies();
        var leaf = new StructuredCode(Condition);

        Assert.Equal(0, bodies.Count(leaf));
        Assert.Throws<ArgumentOutOfRangeException>(() => bodies.Of(leaf, 0));
    }

    private sealed class Bodies : StructuredSequenceWalker<ValueTuple>
    {
        public int Count(StructuredRegion region) => BodyCountOf(region);

        public StructuredSequence Of(StructuredRegion region, int index) => BodyOf(region, index);

        protected override void VisitLeaf(StructuredRegion region, ValueTuple context)
        {
        }
    }
}
