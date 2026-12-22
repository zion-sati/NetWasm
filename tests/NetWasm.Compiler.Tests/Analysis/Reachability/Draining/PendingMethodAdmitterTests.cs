// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.Draining;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Draining.DrainFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Draining;

public sealed class PendingMethodAdmitterTests
{
    private static readonly MethodInstanceModel Managed = Method("Managed");
    private static readonly MethodInstanceModel Imported = Method("Imported");
    private static readonly MethodInstanceModel Body = Method("Body");

    [Fact]
    public void RecordsEveryQueuedMethodAndRequestsTheOnesTheImportLeaves()
    {
        var drain = new DrainSession { Handled = method => method == Imported };
        drain.Session.EnqueueInstance(Managed);
        drain.Session.EnqueueInstance(Imported);
        drain.Session.IntrinsicAddressBodies.Enqueue(new(Body));
        var imports = new Imports();
        var paths = new Paths();
        var requests = ImmutableArray.CreateBuilder<ReachableMethodRequest>();

        new PendingMethodAdmitter(new Taker(), imports, paths).Admit(drain.Session, requests);

        Assert.Equal([Managed, Body], requests.Select(static request => request.Method));
        Assert.Equal([Managed, Imported], drain.Ledger.MethodInstanceOrder);
        Assert.Equal([Managed, Imported], paths.Methods);
        Assert.Equal(2, imports.Applied);
        Assert.Contains(Managed.Definition.DeclaringType, drain.Ledger.Types);
        Assert.Empty(drain.Ledger.Pending);
        Assert.Empty(drain.Session.DiscoveredRequests);
    }

    [Fact]
    public void SurfacesADiscoveryFailureWhereTheMethodIsTaken()
    {
        var drain = new DrainSession { Handled = static _ => throw new InvalidOperationException("classification") };
        drain.Session.EnqueueInstance(Managed);
        var admitter = new PendingMethodAdmitter(new Taker(), new Imports(), new Paths());

        Assert.ThrowsAny<Exception>(() => admitter.Admit(drain.Session, ImmutableArray.CreateBuilder<ReachableMethodRequest>()));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new PendingMethodAdmitter(null!, new Imports(), new Paths()));
        Assert.Throws<ArgumentNullException>(() => new PendingMethodAdmitter(new Taker(), null!, new Paths()));
        Assert.Throws<ArgumentNullException>(() => new PendingMethodAdmitter(new Taker(), new Imports(), null!));
    }

    private sealed class Imports : IReachabilityImportApplier
    {
        public int Applied { get; private set; }

        public void Apply(ReachabilitySession session, ReachabilityImportAnalysis analysis) => Applied++;
    }
}
