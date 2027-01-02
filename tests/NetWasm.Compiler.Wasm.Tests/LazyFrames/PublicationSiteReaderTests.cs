// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.LazyFrames.LazyFrameFixtures;

namespace NetWasm.Compiler.Wasm.Tests.LazyFrames;

public sealed class PublicationSiteReaderTests
{
    private static PublicationSites? Read(MethodEmissionContext context, int[] fallbacks, params int[] zeroSlotsAt) =>
        new PublicationSiteReader(new Clears(zeroSlotsAt), new Fallbacks([.. fallbacks]), new DeferredRootSelector()).Read(Branching(), context);

    [Fact]
    public void ReadsTheBlockOfEachPublishingSafepoint()
    {
        var sites = Read(Context(false, 1, 10), []);

        Assert.NotNull(sites);
        Assert.Equal([new StructuredBlockId(1)], sites.Publishing);
        Assert.Equal([new StructuredBlockId(1)], sites.MayPublish);
        Assert.Equal([1, 10], System.Linq.Enumerable.Order(sites.PublishingOffsets));
    }

    [Fact]
    public void AnAllocationsFallbackOnlyMayPublish()
    {
        var sites = Read(Context(true, 1), [1]);

        Assert.NotNull(sites);
        Assert.Empty(sites.Publishing);
        Assert.Empty(sites.PublishingOffsets);
        Assert.Equal([new StructuredBlockId(1)], sites.MayPublish);
    }

    [Fact]
    public void ASafepointThatLeavesEveryRootUnpublishedPublishesNothing()
    {
        var context = Context(false, 1) with
        {
            RootMap = new(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(Root, 0),
                ImmutableDictionary<int, SafepointRootMap>.Empty.Add(1, new(1, [Root], []) { Deferrable = [Root] })),
        };

        var sites = Read(context, [], 1);

        Assert.NotNull(sites);
        Assert.Empty(sites.MayPublish);
    }

    // A newobj publishes what its constructor's call keeps every time; a call that runs a member through its descriptor only
    // where that member needs an object made first.
    [Theory]
    [InlineData(CilOperation.NewObject, true)]
    [InlineData(CilOperation.Call, false)]
    public void OnlyAConstructionAlwaysPublishesItsConstructorCallsRoots(CilOperation operation, bool publishes)
    {
        var made = new RootSource(RootSourceKind.AllocationTemporary, 0);
        var context = Context(false, 1) with
        {
            RootMap = new(EntryKey, ImmutableDictionary<RootSource, int>.Empty.Add(made, 0),
                ImmutableDictionary<int, SafepointRootMap>.Empty.Add(1, new(1, [], [made]))),
        };
        var method = Branching();
        method = method with
        {
            Blocks = method.Blocks.SetItem(new(1), method.Blocks[new(1)] with { Instructions = [I(1, operation)] }),
        };

        var sites = new PublicationSiteReader(new Clears([]), new Fallbacks([]), new DeferredRootSelector()).Read(method, context);

        Assert.NotNull(sites);
        Assert.Equal([new StructuredBlockId(1)], sites.MayPublish);
        Assert.Equal(publishes ? [new StructuredBlockId(1)] : [], sites.Publishing);
        Assert.Equal(publishes ? [1] : [], sites.PublishingOffsets);
    }

    [Fact]
    public void AnswersNothingForASafepointInNoBlock() => Assert.Null(Read(Context(false, 99), []));

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new PublicationSiteReader(null!, new Fallbacks([]), new DeferredRootSelector()));
        Assert.Throws<ArgumentNullException>(() => new PublicationSiteReader(new Clears([]), null!, new DeferredRootSelector()));
        Assert.Throws<ArgumentNullException>(() => new PublicationSiteReader(new Clears([]), new Fallbacks([]), null!));
    }

    // Slot 0 holds null at each offset given.
    private sealed class Clears(int[] offsets) : IRootClearElisionPlanner
    {
        public IReadOnlyDictionary<(int Offset, bool ConstructorCall), RootSlotSet> Plan(
            StructuredMethod method, MethodEmissionContext context)
        {
            Assert.True(context.RootFrameStartsZeroed);
            var zeroed = new Dictionary<(int, bool), RootSlotSet>();
            foreach (var offset in offsets) zeroed.Add((offset, false), RootSlotSet.All(1));
            return zeroed;
        }
    }
}
