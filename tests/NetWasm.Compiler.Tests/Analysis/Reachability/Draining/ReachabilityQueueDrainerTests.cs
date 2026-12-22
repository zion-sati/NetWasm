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

public sealed class ReachabilityQueueDrainerTests
{
    [Fact]
    public void RunsPassesUntilNothingIsQueued()
    {
        var method = Method("Run");
        var drain = new DrainSession { Analyze = requests => requests.Select(request => Analyzed(request.Method)) };
        drain.Ledger.Pending.Enqueue(method);
        var steps = new Steps(method);

        new ReachabilityQueueDrainer(steps, steps, steps, steps, steps, steps).Drain(drain.Session);

        Assert.Equal(["admit", "publish", "progress", "resolve", "release", "observe"], steps.Log);
        Assert.Equal((1, 2, 1), (steps.Observation.MethodRequestCount, steps.Observation.DispatchCount, steps.Observation.ResolvedDispatchCount));
    }

    [Fact]
    public void RequiresItsCollaboratorsAndSession()
    {
        var steps = new Steps(Method("Run"));

        Assert.Throws<ArgumentNullException>(() => new ReachabilityQueueDrainer(null!, steps, steps, steps, steps, steps));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityQueueDrainer(steps, null!, steps, steps, steps, steps));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityQueueDrainer(steps, steps, null!, steps, steps, steps));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityQueueDrainer(steps, steps, steps, null!, steps, steps));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityQueueDrainer(steps, steps, steps, steps, null!, steps));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityQueueDrainer(steps, steps, steps, steps, steps, null!));
        Assert.Throws<ArgumentNullException>(() => new ReachabilityQueueDrainer(steps, steps, steps, steps, steps, steps).Drain(null!));
    }

    private sealed class Steps(MethodInstanceModel queued) : IPendingMethodAdmitter, IAnalyzedMethodPublisher,
        IPendingDispatchResolver, ITypeSwitchReleaser, IReachabilityClosureObserver, IReachabilityProgressObserver
    {
        public List<string> Log { get; } = [];

        public ReachabilityClosureObservation Observation { get; private set; }

        public void Admit(ReachabilitySession session, ImmutableArray<ReachableMethodRequest>.Builder requests)
        {
            Log.Add("admit");
            session.State.Pending.Clear();
            requests.Add(new(queued));
        }

        public void Publish(ReachabilitySession session, ReachableMethodAnalysis analysis) => Log.Add("publish");

        public DispatchResolutionCount Resolve(ReachabilitySession session)
        {
            Log.Add("resolve");
            return new(2, 1);
        }

        public void Release(ReachabilitySession session) => Log.Add("release");

        public void Observe(ReachabilityClosureObservation observation)
        {
            Log.Add("observe");
            Observation = observation;
        }

        public void Observe(ReachabilityLedger ledger) => Log.Add("progress");
    }
}
