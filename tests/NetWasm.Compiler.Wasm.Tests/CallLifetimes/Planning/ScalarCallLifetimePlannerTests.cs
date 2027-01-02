// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;
using static NetWasm.Compiler.Wasm.Tests.CallLifetimes.Planning.PlanningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.CallLifetimes.Planning;

// The plan asks for the candidates, then the looped body, then its flow, then the calls, and stops at the first that finds
// nothing.
public sealed class ScalarCallLifetimePlannerTests
{
    private readonly Candidates _candidates = new();
    private readonly Loops _loops = new();
    private readonly Flow _flow = new();
    private readonly CallLocals _callLocals = new();
    private readonly StructuredMethod _method = Method(LoopHeader(CliValueKind.F8));

    [Fact]
    public void PlansTheCallsTheFinderNamesOverTheFlowItReceives()
    {
        var plan = Planner().Plan(_method, ScalarCallPreservationPolicy.Conservative);

        Assert.Equal([10], plan.CallLocals.Keys.ToArray());
        Assert.Equal([0, 2], plan.CallLocals[10].ToArray());
        Assert.Same(_method.Header, _candidates.Header);
        Assert.Same(_method.Header, _loops.Header);
        Assert.Equal(ScalarCallPreservationPolicy.Conservative, _candidates.Policy);
        Assert.Same(_loops.Result, _flow.Body);
        Assert.Same(_candidates.Result, _flow.Candidates);
        Assert.Same(_loops.Result, _callLocals.Body);
        Assert.Same(_candidates.Result, _callLocals.Candidates);
        Assert.Same(_flow.Result, _callLocals.Flow);
    }

    [Fact]
    public void ADisabledPolicyAnalyzesNothing()
    {
        Assert.Same(ScalarCallLifetimePlan.Empty, Planner().Plan(_method, ScalarCallPreservationPolicy.Disabled));
        Assert.Equal(0, _candidates.Calls);
    }

    [Fact]
    public void AMethodWithAnExceptionGroupAnalyzesNothing()
    {
        var group = new StructuredExceptionGroupId(0);
        var method = _method with
        {
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(group, new(group, null, 0, 10, [], [], [], null, null)),
        };

        Assert.Same(ScalarCallLifetimePlan.Empty, Planner().Plan(method, ScalarCallPreservationPolicy.Conservative));
        Assert.Equal(0, _candidates.Calls);
    }

    [Fact]
    public void NoCandidatesStopsBeforeTheLoopsAreFound()
    {
        _candidates.Result = [];

        Assert.Same(ScalarCallLifetimePlan.Empty, Planner().Plan(_method, ScalarCallPreservationPolicy.Conservative));
        Assert.Equal(0, _loops.Calls);
    }

    [Fact]
    public void NoLoopStopsBeforeTheFlowIsSolved()
    {
        _loops.Result = null;

        Assert.Same(ScalarCallLifetimePlan.Empty, Planner().Plan(_method, ScalarCallPreservationPolicy.Conservative));
        Assert.Equal(0, _flow.Calls);
    }

    [Fact]
    public void NoCallsToPreserveIsTheEmptyPlan()
    {
        _callLocals.Result = ImmutableDictionary<int, ImmutableArray<int>>.Empty;

        Assert.Same(ScalarCallLifetimePlan.Empty, Planner().Plan(_method, ScalarCallPreservationPolicy.Conservative));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new ScalarCallLifetimePlanner(null!, _loops, _flow, _callLocals));
        Assert.Throws<ArgumentNullException>(() => new ScalarCallLifetimePlanner(_candidates, null!, _flow, _callLocals));
        Assert.Throws<ArgumentNullException>(() => new ScalarCallLifetimePlanner(_candidates, _loops, null!, _callLocals));
        Assert.Throws<ArgumentNullException>(() => new ScalarCallLifetimePlanner(_candidates, _loops, _flow, null!));
        Assert.Throws<ArgumentNullException>(() => Planner().Plan(null!, ScalarCallPreservationPolicy.Conservative));
    }

    private ScalarCallLifetimePlanner Planner() => new(_candidates, _loops, _flow, _callLocals);

    private sealed class Candidates : IScalarCandidateFinder
    {
        public ImmutableHashSet<int> Result { get; set; } = [0, 2];

        public StructuredMethodHeader? Header { get; private set; }

        public ScalarCallPreservationPolicy Policy { get; private set; }

        public int Calls { get; private set; }

        public ImmutableHashSet<int> Find(StructuredMethodHeader header, ScalarCallPreservationPolicy policy)
        {
            Calls++;
            Header = header;
            Policy = policy;
            return Result;
        }
    }

    private sealed class Loops : ILoopedBodyFinder
    {
        public LoopedBody? Result { get; set; } = LoopBody();

        public StructuredMethodHeader? Header { get; private set; }

        public int Calls { get; private set; }

        public LoopedBody? Find(StructuredMethodHeader header)
        {
            Calls++;
            Header = header;
            return Result;
        }
    }

    private sealed class Flow : ICallLifetimeFlowSolver
    {
        public CallLifetimeFlow Result { get; } = new(new Dictionary<int, HashSet<int>>(), new Dictionary<int, HashSet<int>>());

        public LoopedBody? Body { get; private set; }

        public ImmutableHashSet<int>? Candidates { get; private set; }

        public int Calls { get; private set; }

        public CallLifetimeFlow Solve(LoopedBody body, ImmutableHashSet<int> candidates)
        {
            Calls++;
            Body = body;
            Candidates = candidates;
            return Result;
        }
    }

    private sealed class CallLocals : ICallLocalFinder
    {
        public ImmutableDictionary<int, ImmutableArray<int>> Result { get; set; } =
            ImmutableDictionary<int, ImmutableArray<int>>.Empty.Add(10, [0, 2]);

        public LoopedBody? Body { get; private set; }

        public ImmutableHashSet<int>? Candidates { get; private set; }

        public CallLifetimeFlow? Flow { get; private set; }

        public ImmutableDictionary<int, ImmutableArray<int>> Find(
            LoopedBody body, ImmutableHashSet<int> candidates, CallLifetimeFlow flow)
        {
            Body = body;
            Candidates = candidates;
            Flow = flow;
            return Result;
        }
    }
}
