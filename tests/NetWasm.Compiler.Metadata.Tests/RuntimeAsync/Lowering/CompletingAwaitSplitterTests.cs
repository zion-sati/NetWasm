// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class CompletingAwaitSplitterTests
{
    private readonly FakeSuspensions _suspensions = new("Completing");

    private CompletingAwaitSplitter Splitter() => new(_suspensions, new ReturnedResultChecker(_suspensions));

    [Fact]
    public void KeepsEveryAwaitWhereNoneCallsDirectly()
    {
        ImmutableArray<RuntimeAsyncSite> sites = [Site(1, 0)];

        var split = Splitter().Split(Body(Call("Completing")), sites);

        Assert.Equal(sites, split.Suspending);
        Assert.Empty(split.Completing);
    }

    [Fact]
    public void SplitsOffDirectAwaitsOfMethodsThatCannotSuspendAndNumbersTheRest()
    {
        var body = Body(Call("Completing"), Call("Run"), (CilOperation.Nop, null));
        ImmutableArray<RuntimeAsyncSite> sites =
        [
            Site(1, 1) with { DirectCallOffset = 0 },
            Site(2, 2) with { DirectCallOffset = 1 },
            Site(3, 3),
        ];

        var split = Splitter().Split(body, sites);

        var completing = Assert.Single(split.Completing);
        Assert.Equal(1, completing.Key);
        Assert.True(completing.Value.TakesReturned);
        Assert.Equal([2, 3], split.Suspending.Select(site => site.Offset));
        Assert.Equal([1, 2], split.Suspending.Select(site => site.Number));
    }

    [Fact]
    public void KeepsDirectAwaitsOfMethodsThatMaySuspendAndOfCallsItCannotName()
    {
        var body = Body(Call("Run"), (CilOperation.Call, null));
        ImmutableArray<RuntimeAsyncSite> sites =
        [
            Site(1, 1) with { DirectCallOffset = 0 },
            Site(2, 2) with { DirectCallOffset = 1 },
        ];

        var split = Splitter().Split(body, sites);

        Assert.Equal(sites, split.Suspending);
        Assert.Empty(split.Completing);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new CompletingAwaitSplitter(null!, new ReturnedResultChecker(_suspensions)));
        Assert.Throws<ArgumentNullException>(() => new CompletingAwaitSplitter(_suspensions, null!));
    }

    private static (CilOperation, CilOperand?) Call(string name) =>
        (CilOperation.Call, new CilOperand.MethodInstance(Method(name, TaskOf(Reference))));
}
