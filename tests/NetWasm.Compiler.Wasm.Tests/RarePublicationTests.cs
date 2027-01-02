// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class RarePublicationTests
{
    [Theory]
    [InlineData(CilOperation.LoadStaticField, false, false, true)]
    [InlineData(CilOperation.LoadStaticFieldAddress, false, false, true)]
    [InlineData(CilOperation.StoreStaticField, false, false, true)]
    [InlineData(CilOperation.NewObject, true, false, true)]
    [InlineData(CilOperation.NewObject, false, false, false)]
    [InlineData(CilOperation.CallVirtual, false, true, true)]
    [InlineData(CilOperation.CallVirtual, true, false, false)]
    [InlineData(CilOperation.LoadField, true, false, false)]
    public void AnInstructionThatCollectsOnlyOnABranchPublishesThere(CilOperation operation, bool inlineAllocation, bool idleTarget, bool rare)
    {
        var context = CreateMethodEmissionContext() with { ConditionalAllocationRoots = inlineAllocation };

        Assert.Equal(rare, RarePublication.Is(I(0, operation), new(0, [], []) { IdleTargets = idleTarget ? ["idle"] : [] }, context));
    }

    [Fact]
    public void AnInlineStringAllocationPublishesOnItsFallback()
    {
        var context = CreateMethodEmissionContext() with { StringAllocations = [4] };

        Assert.True(RarePublication.Is(I(4, CilOperation.Call), new(4, [], []), context));
        Assert.False(RarePublication.Is(I(5, CilOperation.Call), new(5, [], []), context));
    }

    // Not where a handler or a filter of the method could see the frame's roots.
    [Fact]
    public void RootsMayWaitOnlyOutsideProtectedBlocksAndFilters()
    {
        var context = CreateMethodEmissionContext();

        Assert.True(context.MayDeferRoots);
        Assert.False((context with { ActiveExceptionGroup = new(new(0), null, 0, 0, [], [], [], null, null) }).MayDeferRoots);
        Assert.False((context with { IsFilterFunclet = true }).MayDeferRoots);
        Assert.False((context with { FilterEnvironment = context.FilterEnvironment with { RootSlotCount = 1 } }).MayDeferRoots);
    }
}
