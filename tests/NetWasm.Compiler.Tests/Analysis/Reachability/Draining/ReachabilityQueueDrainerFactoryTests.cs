// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ManagedCallSites;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Draining.DrainFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Draining;

public sealed class ReachabilityQueueDrainerFactoryTests
{
    [Fact]
    public void ComposesADrainerThatTakesWhatIsQueued()
    {
        var drain = new DrainSession { Handled = static _ => true };
        drain.Session.EnqueueInstance(Method("Run"));
        var imports = new Imports();
        var closure = new Closure();

        ReachabilityQueueDrainerFactory.Create(new Applier(), imports, new Targets(), new AskedStructComparisons(), new ManagedCallSiteLedgerWriter(),
            new CompilerDiagnosticProvenanceBinder(), closure, new Progress(), QueuedClosureWorkOrder.Instance, new Openings(),
            new Groups()).Drain(drain.Session);

        Assert.Empty(drain.Ledger.Pending);
        Assert.Equal(1, imports.Applied);
        Assert.Equal(1, closure.Passes);
    }

    private sealed class Applier : IReachableMethodApplier
    {
        public void Apply(ReachabilitySession session, ReachableMethodAnalysis analysis) => throw new NotSupportedException();
    }

    private sealed class Imports : IReachabilityImportApplier
    {
        public int Applied { get; private set; }

        public void Apply(ReachabilitySession session, ReachabilityImportAnalysis analysis) => Applied++;
    }

    private sealed class Targets : IDispatchTargetResolver
    {
        public DispatchTargetModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver) => throw new NotSupportedException();
    }

    private sealed class Closure : IReachabilityClosureObserver
    {
        public int Passes { get; private set; }

        public void Observe(ReachabilityClosureObservation observation) => Passes++;
    }

    private sealed class Progress : IReachabilityProgressObserver
    {
        public void Observe(ReachabilityLedger ledger) => throw new NotSupportedException();
    }

    private sealed class Openings : ITypeSwitchOpenings
    {
        public ImmutableArray<(TypeSwitchMethod Method, int Group)> Take(TypeSwitchLedger switches, RuntimeTypeFactReads reads) => [];
    }

    private sealed class Groups : ITypeSwitchGroupApplier
    {
        public void Apply(ReachabilitySession session, TypeSwitchMethod method, int group) => throw new NotSupportedException();
    }
}
