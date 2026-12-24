// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.Reachability.Draining;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Draining.DrainFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Draining;

public sealed class AnalyzedMethodPublisherTests
{
    [Fact]
    public void AppliesTheAnalysisOnItsMethodsPathAndRecordsItsCallSites()
    {
        var drain = new DrainSession();
        var analysis = Analyzed(Method("Run"));
        var applier = new Applier();
        var writer = new Writer();
        var paths = new Paths();

        new AnalyzedMethodPublisher(applier, writer, paths).Publish(drain.Session, analysis);

        Assert.Same(analysis, Assert.Single(applier.Applied));
        Assert.Equal([analysis.Method], paths.Methods);
        Assert.Same(drain.Ledger, Assert.Single(writer.Ledgers));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new AnalyzedMethodPublisher(null!, new Writer(), new Paths()));
        Assert.Throws<ArgumentNullException>(() => new AnalyzedMethodPublisher(new Applier(), null!, new Paths()));
        Assert.Throws<ArgumentNullException>(() => new AnalyzedMethodPublisher(new Applier(), new Writer(), null!));
    }

    private sealed class Applier : IReachableMethodApplier
    {
        public List<ReachableMethodAnalysis> Applied { get; } = [];

        public void Apply(ReachabilitySession session, ReachableMethodAnalysis analysis) => Applied.Add(analysis);
    }

    private sealed class Writer : IManagedCallSiteLedgerWriter
    {
        public List<ReachabilityLedger> Ledgers { get; } = [];

        public void Write(ReachabilityLedger ledger, ImmutableArray<ManagedCallSite> callSites) => Ledgers.Add(ledger);
    }
}
