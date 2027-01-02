// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.GarbageCollection.Tests.DispatchedCalls;

namespace NetWasm.Compiler.GarbageCollection.Tests;

public sealed class IdleTargetReaderTests
{
    // One target collects, so it stores the call's roots and the others need none.
    [Theory]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.Call)]
    public void TheTargetsBesideTheOneThatCollectsAreIdle(CilOperation operation)
    {
        var request = Request([Target(2).Method], operation: operation);

        Assert.Equal([Target(1).Method.CanonicalName, Target(3).Method.CanonicalName],
            Reader(Site(request.Method, Target(1), Target(2), Target(3)), request).Read(request).Order());
    }

    // Two classes that run one method are one target that stores the roots. Of two methods that collect each stores them,
    // where that is wanted.
    [Fact]
    public void SeveralMethodsStoreTheRootsOnlyWhereAsked()
    {
        var request = Request([Target(2).Method, Target(3).Method]);
        var twice = Target(2) with { ReceiverType = Target(4).ReceiverType };

        Assert.Equal([Target(1).Method.CanonicalName], Reader(Site(request.Method, Target(1), Target(2), twice), request).Read(request));
        Assert.Empty(Reader(Site(request.Method, Target(1), Target(2), Target(3)), request).Read(request));
        Assert.Equal([Target(1).Method.CanonicalName],
            Reader(Site(request.Method, Target(1), Target(2), Target(3)), request, severalMayCollect: true).Read(request));
    }

    [Fact]
    public void ACallNoneOfWhoseTargetsCollectsHasNothingToStore()
    {
        var request = Request([]);

        Assert.Empty(Reader(Site(request.Method, Target(1), Target(2)), request).Read(request));
        Assert.Empty(Reader(Site(request.Method, Target(1), Target(2)), request, severalMayCollect: true).Read(request));
    }

    // A handler sees the frame's roots, and a class that an edit adds may bring a method that collects.
    [Fact]
    public void AProtectedCallAndOneOpenToMoreClassesHaveNone()
    {
        var isProtected = Request([Target(2).Method], isProtected: true);
        var open = Request([Target(2).Method]);

        Assert.Empty(Reader(Site(isProtected.Method, Target(1), Target(2)), isProtected).Read(isProtected));
        Assert.Empty(Reader(Site(open.Method, Target(1), Target(2)) with { OpenReceivers = true }, open).Read(open));
    }

    [Fact]
    public void AnInstructionThatDoesNotDispatchHasNone()
    {
        var request = Request([Target(2).Method]);
        var reader = Reader(Site(request.Method, Target(1), Target(2)), request);

        Assert.Empty(reader.Read(request with { Instruction = request.Method.Body.Instructions[0] }));
        Assert.Empty(new IdleTargetReader(Lookups.NoEntries<string, DispatchCallSiteModel>(), new Members(), false).Read(request));
    }

    [Fact]
    public void NeedsItsPartsAndARequest()
    {
        var sites = Lookups.NoEntries<string, DispatchCallSiteModel>();
        Assert.Throws<ArgumentNullException>(() => new IdleTargetReader(null!, new Members(), false));
        Assert.Throws<ArgumentNullException>(() => new IdleTargetReader(sites, null!, false));
        Assert.Throws<ArgumentNullException>(() => new IdleTargetReader(sites, new Members(), false).Read(null!));
    }

    private static IdleTargetReader Reader(DispatchCallSiteModel site, RootDecisionRequest request, bool severalMayCollect = false) =>
        new IdleTargetReader(Lookups.Of(new Dictionary<string, DispatchCallSiteModel> { [CallSite(request.Method)] = site }), new Members(), severalMayCollect);

    private sealed class Members : ICollectingTargetClassifier
    {
        public bool Collects(DispatchTargetModel target, RootDecisionRequest request) =>
            request.AllocatingMethods.Contains(target.Method.Definition.Key);
    }
}
