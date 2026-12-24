// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

public sealed class RuntimeReachabilityExpanderTests
{
    [Theory]
    [InlineData(true, "dispatch,exceptions,grow,verify,apply,arrays,adapters")]
    [InlineData(false, "dispatch,exceptions,grow,apply,arrays,adapters")]
    public void RunsEveryExpansionInOrder(bool verifies, string expected)
    {
        var closure = new ExpansionSession();
        var steps = new Steps();

        new RuntimeReachabilityExpander(steps, steps, steps, steps, steps, steps, steps, steps, verifies).Expand(closure.Session);

        Assert.Equal(expected.Split(','), steps.Log);
        Assert.Equal(["shared object dispatch", "intrinsic type root plan", "intrinsic type roots",
            "object array delegate adapters"], steps.Recorded);
        Assert.Same(closure.Session.IntrinsicTypeRoots, steps.Known);
    }

    [Fact]
    public void RequiresItsCollaboratorsAndSession()
    {
        var s = new Steps();

        Assert.Throws<ArgumentNullException>(() => new RuntimeReachabilityExpander(null!, s, s, s, s, s, s, s, false));
        Assert.Throws<ArgumentNullException>(() => new RuntimeReachabilityExpander(s, null!, s, s, s, s, s, s, false));
        Assert.Throws<ArgumentNullException>(() => new RuntimeReachabilityExpander(s, s, null!, s, s, s, s, s, false));
        Assert.Throws<ArgumentNullException>(() => new RuntimeReachabilityExpander(s, s, s, null!, s, s, s, s, false));
        Assert.Throws<ArgumentNullException>(() => new RuntimeReachabilityExpander(s, s, s, s, null!, s, s, s, false));
        Assert.Throws<ArgumentNullException>(() => new RuntimeReachabilityExpander(s, s, s, s, s, null!, s, s, false));
        Assert.Throws<ArgumentNullException>(() => new RuntimeReachabilityExpander(s, s, s, s, s, s, null!, s, false));
        Assert.Throws<ArgumentNullException>(() => new RuntimeReachabilityExpander(s, s, s, s, s, s, s, null!, false));
        Assert.Throws<ArgumentNullException>(() => new RuntimeReachabilityExpander(s, s, s, s, s, s, s, s, false).Expand(null!));
    }

    private sealed class Steps : ISharedObjectDispatchExpander, IDelegateExceptionExpander, IIntrinsicTypeRootGrower,
        IIntrinsicTypeRootVerifier, IIntrinsicTypeRootApplier, ISharedArrayRooter, IDelegateAdapterExpander, IAnalysisStepRecorder
    {
        private bool _dispatched;

        public List<string> Log { get; } = [];

        public List<string> Recorded { get; } = [];

        public RuntimeIntrinsicTypeRoots? Known { get; private set; }

        // Shared object dispatch, delegate exceptions and delegate adapters share a signature; they run in that order.
        void ISharedObjectDispatchExpander.Expand(ReachabilitySession session)
        {
            _dispatched = true;
            Log.Add("dispatch");
        }

        void IDelegateExceptionExpander.Expand(ReachabilitySession session) => Log.Add(_dispatched ? "exceptions" : "early");

        void IDelegateAdapterExpander.Expand(ReachabilitySession session) => Log.Add("adapters");

        public RuntimeIntrinsicTypeRootPlan Grow(ReachabilitySession session, RuntimeIntrinsicTypeRoots known)
        {
            Known = known;
            Log.Add("grow");
            return RuntimeIntrinsicTypeRootPlan.Empty;
        }

        public void Verify(ReachabilitySession session, RuntimeIntrinsicTypeRootPlan grown) => Log.Add("verify");

        public void Apply(ReachabilitySession session, RuntimeIntrinsicTypeRootPlan intrinsicRoots) => Log.Add("apply");

        public void Root(ReachabilitySession session, IEnumerable<CliTypeIdentity> plannedAllocatedTypes) => Log.Add("arrays");

        public T Record<T>(string step, Func<T> run)
        {
            Recorded.Add(step);
            return run();
        }

        public void Record(string step, Action run)
        {
            Recorded.Add(step);
            run();
        }
    }
}
