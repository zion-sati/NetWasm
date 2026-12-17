// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Draft;

// The sequences a draft region holds, by index: asking a region for a body it does not have fails, and a leaf holds
// none.
public sealed class StructuredDraftBodiesTests
{
    private static readonly BasicBlock Condition = new(0, 0, []);
    private static readonly StructuredSequenceDraft Body = new([new StructuredBlockDraft(Condition)]);

    public static TheoryData<string> Containers => [.. Regions.Keys];

    private static Dictionary<string, StructuredRegionDraft> Regions { get; } = new()
    {
        ["if"] = new StructuredIfDraft(Condition, Body, Body),
        ["loop"] = new StructuredLoopDraft(Condition, true, Body, Body, Body),
        ["post-test loop"] = new StructuredPostTestLoopDraft(Body, Condition, true, Body, Body),
        ["labeled block"] = new StructuredLabeledBlockDraft(1, Body),
        ["labeled loop"] = new StructuredLabeledLoopDraft(1, Body),
        ["dispatcher"] = new StructuredDispatcherDraft(null, [], [new(1, Body)]),
        ["sequence"] = Body,
    };

    [Theory]
    [MemberData(nameof(Containers))]
    public void AskingForABodyPastTheLastFails(string container)
    {
        var region = Regions[container];
        var count = StructuredDraftBodies.Count(region);

        for (var index = 0; index < count; index++)
        {
            Assert.Same(Body, StructuredDraftBodies.Body(region, index));
        }
        // A dispatcher's exits are an array, which checks the index itself.
        if (region is StructuredDispatcherDraft)
            Assert.Throws<IndexOutOfRangeException>(() => StructuredDraftBodies.Body(region, count));
        else
            Assert.Throws<ArgumentOutOfRangeException>(() => StructuredDraftBodies.Body(region, count));
    }

    [Fact]
    public void ALeafHoldsNoBodyAndCannotTakeOne()
    {
        var leaf = new StructuredBlockDraft(Condition);

        Assert.Equal(0, StructuredDraftBodies.Count(leaf));
        Assert.False(StructuredDraftBodies.HasBodies(leaf));
        Assert.Throws<ArgumentOutOfRangeException>(() => StructuredDraftBodies.Body(leaf, 0));
        Assert.Equal(
            "A StructuredBlockDraft holds no sequence. (Parameter 'region')",
            Assert.Throws<ArgumentException>(() => StructuredDraftBodies.With(leaf, [Body])).Message);
    }
}
