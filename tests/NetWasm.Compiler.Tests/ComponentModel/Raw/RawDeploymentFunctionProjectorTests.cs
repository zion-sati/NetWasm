// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Catalogs;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.ComponentModel.Worlds;

namespace NetWasm.Compiler.Tests.ComponentModel.Raw;

public sealed class RawDeploymentFunctionProjectorTests
{
    [Fact]
    public void ProjectsTheApplicationAndTheRuntimePlanAndMergesTheirFunctions()
    {
        var fixture = RawDeploymentFixture.Create();
        var planner = new Planner(fixture.Runtime);
        var functions = new Functions();
        var merger = new Merger();

        var projection = new RawDeploymentFunctionProjector(planner, functions, merger)
            .Project(fixture.Application, "runtime.wit", "runtime");

        Assert.Same(fixture.Application, projection.AdapterPlans[0]);
        Assert.Same(fixture.Runtime, projection.AdapterPlans[1]);
        Assert.Same(fixture.Application, planner.Application);
        Assert.Equal(("runtime.wit", "runtime"), (planner.Path, planner.World));
        Assert.Equal([fixture.Application, fixture.Runtime], functions.Projected);
        Assert.Equal(functions.For(fixture.Application), merger.Application);
        Assert.Equal(functions.For(fixture.Runtime), merger.Runtime);
        Assert.Equal(merger.Result, projection.RequiredImports);
    }

    [Fact]
    public void RejectsMissingPlanAndBlankRuntimePath()
    {
        var fixture = RawDeploymentFixture.Create();
        var subject = new RawDeploymentFunctionProjector(new Planner(fixture.Runtime), new Functions(), new Merger());

        Assert.Throws<ArgumentNullException>(() => subject.Project(null!, "runtime.wit", "runtime"));
        Assert.Throws<ArgumentException>(() => subject.Project(fixture.Application, " ", "runtime"));
        Assert.Throws<ArgumentNullException>(() => subject.Project(fixture.Application, null!, "runtime"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void RequiresEveryCollaborator(int missing)
    {
        var fixture = RawDeploymentFixture.Create();

        Assert.Throws<ArgumentNullException>(() => new RawDeploymentFunctionProjector(
            missing == 0 ? null! : new Planner(fixture.Runtime),
            missing == 1 ? null! : new Functions(),
            missing == 2 ? null! : new Merger()));
    }

    // The projector composed of its real actors.
    [Fact]
    public void ComposedOfItsActorsSelectsOnlyRuntimeOwnedObservationsAndProjectsStableFunctions()
    {
        var fixture = RawDeploymentFixture.Create();
        var subject = new RawDeploymentFunctionProjector(
            new RawRuntimeBindingPlanner(fixture.Documents, fixture.Catalogs, fixture.Plans, fixture.Signatures, new WitWorldSelector(new WitWorldSpecifierFormatter())),
            new RawBindingFunctionProjector(new RawDeploymentTypeFormatter()),
            new WitInterfaceFunctionMerger());

        var projection = subject.Project(fixture.Application, "runtime.wit", "runtime");

        Assert.Collection(
            projection.RequiredImports,
            function =>
            {
                Assert.Equal("example:application/api@1.0.0", function.Interface);
                Assert.Equal("zeta", function.Name);
            },
            function =>
            {
                Assert.Equal("example:runtime/api@1.0.0", function.Interface);
                Assert.Equal("alpha", function.Name);
                Assert.Equal("u32", Assert.Single(function.Parameters));
                Assert.Equal("s32", Assert.Single(function.Results));
            });
        Assert.Same(fixture.Application, projection.AdapterPlans[0]);
        Assert.Same(fixture.Runtime, projection.AdapterPlans[1]);
    }

    private sealed class Planner(RawValidatedBindingPlan runtime) : IRawRuntimeBindingPlanner
    {
        public RawValidatedBindingPlan? Application { get; private set; }

        public string? Path { get; private set; }

        public string? World { get; private set; }

        public RawValidatedBindingPlan Plan(RawValidatedBindingPlan application, string runtimeWitPath, string? runtimeWorld)
        {
            Application = application;
            Path = runtimeWitPath;
            World = runtimeWorld;
            return runtime;
        }
    }

    private sealed class Functions : IRawBindingFunctionProjector
    {
        public List<RawValidatedBindingPlan> Projected { get; } = [];

        public ImmutableArray<WitInterfaceFunction> For(RawValidatedBindingPlan plan) =>
            [new($"example:{Projected.IndexOf(plan)}/api@1.0.0", "function", [], [])];

        public ImmutableArray<WitInterfaceFunction> Project(RawValidatedBindingPlan plan)
        {
            Projected.Add(plan);
            return For(plan);
        }
    }

    private sealed class Merger : IWitInterfaceFunctionMerger
    {
        public ImmutableArray<WitInterfaceFunction> Application { get; private set; }

        public ImmutableArray<WitInterfaceFunction> Runtime { get; private set; }

        public ImmutableArray<WitInterfaceFunction> Result { get; } = [new("example:merged/api@1.0.0", "merged", [], [])];

        public ImmutableArray<WitInterfaceFunction> Merge(
            ImmutableArray<WitInterfaceFunction> application, ImmutableArray<WitInterfaceFunction> runtime)
        {
            Application = application;
            Runtime = runtime;
            return Result;
        }
    }
}
