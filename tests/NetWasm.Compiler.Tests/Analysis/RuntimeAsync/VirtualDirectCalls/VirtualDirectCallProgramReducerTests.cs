// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.RuntimeAsync;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls.VirtualDirectFixtures;

namespace NetWasm.Compiler.Tests.Analysis.RuntimeAsync.VirtualDirectCalls;

// The reducer applies the plan: a body with a dropped request is downgraded, a declining one gets the decline call, one
// that is both is downgraded first, and each is rewritten once.
public sealed class VirtualDirectCallProgramReducerTests
{
    private readonly Planner _planner = new();
    private readonly Downgrader _downgrader = new();
    private readonly Inserter _inserter = new();
    private readonly ManagedMethodBody _first = Managed(Method(10, "First"));
    private readonly ManagedMethodBody _second = Managed(Method(11, "Second"));
    private readonly ManagedMethodBody _third = Managed(Method(12, "Third"));

    [Fact]
    public void ANothingPlanReducesToNothing()
    {
        _planner.Result = PlanOf();

        Assert.Empty(Reducer().Reduce(Program([_first]), ReachabilityRoots.Empty));
        Assert.Empty(_downgrader.Calls);
        Assert.Empty(_inserter.Calls);
    }

    [Fact]
    public void ADroppedRequestIsDowngraded()
    {
        _planner.Result = PlanOf(dropped: [(_first, [0, 3])]);

        var result = Reducer().Reduce(Program([_first]), ReachabilityRoots.Empty);

        var (input, requests, output) = Assert.Single(_downgrader.Calls);
        Assert.Same(_first.Body, input);
        Assert.Equal([0, 3], requests.Order());
        Assert.Same(output, Assert.Single(result).Value);
        Assert.Equal(_first.Method.CanonicalName, Assert.Single(result).Key);
        Assert.Empty(_inserter.Calls);
    }

    [Fact]
    public void ADecliningMethodGetsTheDeclineCall()
    {
        _planner.Result = PlanOf(declining: [_second]);

        var result = Reducer().Reduce(Program([_second]), ReachabilityRoots.Empty);

        var (input, output) = Assert.Single(_inserter.Calls);
        Assert.Same(_second.Body, input);
        Assert.Same(output, result[_second.Method.CanonicalName]);
        Assert.Empty(_downgrader.Calls);
    }

    [Fact]
    public void AMethodBothDroppedAndDecliningIsDowngradedThenGetsTheDeclineCall()
    {
        _planner.Result = PlanOf(declining: [_third], dropped: [(_third, [0])]);

        var result = Reducer().Reduce(Program([_third]), ReachabilityRoots.Empty);

        Assert.Same(_third.Body, Assert.Single(_downgrader.Calls).Input);
        Assert.Same(Assert.Single(_downgrader.Calls).Output, Assert.Single(_inserter.Calls).Input);
        Assert.Same(Assert.Single(_inserter.Calls).Output, Assert.Single(result).Value);
    }

    [Fact]
    public void EachMethodIsRewrittenOnce()
    {
        _planner.Result = PlanOf(declining: [_second, _third], dropped: [(_first, [0]), (_third, [0])]);

        var result = Reducer().Reduce(Program([_first, _second, _third]), ReachabilityRoots.Empty);

        Assert.Equal(3, result.Count);
        Assert.Equal(2, _downgrader.Calls.Count);
        Assert.Equal(2, _inserter.Calls.Count);
    }

    [Fact]
    public void AsksThePlannerAboutTheProgram()
    {
        var program = Program([_first]);

        Reducer().Reduce(program, ReachabilityRoots.Empty);

        Assert.Same(program, _planner.Program);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new VirtualDirectCallProgramReducer(null!, _downgrader, _inserter));
        Assert.Throws<ArgumentNullException>(() => new VirtualDirectCallProgramReducer(_planner, null!, _inserter));
        Assert.Throws<ArgumentNullException>(() => new VirtualDirectCallProgramReducer(_planner, _downgrader, null!));
        Assert.Throws<ArgumentNullException>(() => Reducer().Reduce(null!, ReachabilityRoots.Empty));
    }

    private VirtualDirectCallProgramReducer Reducer() => new(_planner, _downgrader, _inserter);

    private static DirectRequestPlan PlanOf(
        ManagedMethodBody[]? declining = null,
        (ManagedMethodBody Body, int[] Requests)[]? dropped = null)
    {
        ManagedMethodBody[] all = [.. (declining ?? []), .. (dropped ?? []).Select(static entry => entry.Body)];
        return new DirectRequestPlan(
            all.DistinctBy(static body => body.Method.CanonicalName).ToDictionary(static body => body.Method.CanonicalName),
            (declining ?? []).Select(static body => body.Method.CanonicalName).ToHashSet(),
            (dropped ?? []).ToDictionary(static entry => entry.Body.Method.CanonicalName, static entry => entry.Requests.ToHashSet()));
    }

    private sealed class Planner : IDirectRequestPlanner
    {
        public DirectRequestPlan Result { get; set; } = PlanOf();

        public ReachableProgram? Program { get; private set; }

        public DirectRequestPlan Plan(ReachableProgram program)
        {
            Program = program;
            return Result;
        }
    }

    private sealed class Downgrader : IVirtualRequestDowngrader
    {
        public List<(CilMethodBody Input, IReadOnlySet<int> Requests, CilMethodBody Output)> Calls { get; } = [];

        public CilMethodBody Downgrade(CilMethodBody body, IReadOnlySet<int> requests)
        {
            var output = Managed(Method(90 + Calls.Count, "Downgraded")).Body;
            Calls.Add((body, requests, output));
            return output;
        }
    }

    private sealed class Inserter : IDeclineCallInserter
    {
        public List<(CilMethodBody Input, CilMethodBody Output)> Calls { get; } = [];

        public CilMethodBody Insert(CilMethodBody body)
        {
            var output = Managed(Method(80 + Calls.Count, "Inserted")).Body;
            Calls.Add((body, output));
            return output;
        }
    }
}
