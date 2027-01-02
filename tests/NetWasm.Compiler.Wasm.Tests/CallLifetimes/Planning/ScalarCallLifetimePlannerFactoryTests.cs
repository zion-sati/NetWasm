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

// The planner composed of its actors preserves the loop's local across the call after the loop.
public sealed class ScalarCallLifetimePlannerFactoryTests
{
    private static readonly ControlFlowNaturalLoopAnalyzer Loops = new(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()));

    [Theory]
    [InlineData(CliValueKind.F4)]
    [InlineData(CliValueKind.F8)]
    [InlineData(CliValueKind.I8)]
    public void TheComposedPlannerPreservesTheLoopsLocalAcrossTheCallAfterIt(CliValueKind kind)
    {
        var planner = ScalarCallLifetimePlannerFactory.Create(
            new ControlFlowGraphBuilderFactory().Create(), Loops, CallingInstructionClassifier.Instance);

        var plan = planner.Plan(Method(LoopHeader(kind)), ScalarCallPreservationPolicy.Conservative);

        Assert.Equal([10], plan.CallLocals.Keys.ToArray());
        Assert.Equal([0], plan.CallLocals[10].ToArray());
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();

        Assert.Throws<ArgumentNullException>(() => ScalarCallLifetimePlannerFactory.Create(null!, Loops, CallingInstructionClassifier.Instance));
        Assert.Throws<ArgumentNullException>(() => ScalarCallLifetimePlannerFactory.Create(graphs, null!, CallingInstructionClassifier.Instance));
        Assert.Throws<ArgumentNullException>(() => ScalarCallLifetimePlannerFactory.Create(graphs, Loops, null!));
    }
}
