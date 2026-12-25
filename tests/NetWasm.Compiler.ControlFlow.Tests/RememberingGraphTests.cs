// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests;

using static ControlFlowTestSupport;

// The builder and the validator that remember, and the factories that hand the same one to all who ask.
public sealed class RememberingGraphTests
{
    [Fact]
    public void ABodysGraphIsBuiltOnceAndEachBodyHasItsOwn()
    {
        var graphs = new CountingGraphs();
        var remembering = new RememberingControlFlowGraphBuilder(graphs, new RecentResults<CilMethodBody, ControlFlowGraph>());
        var body = Returning();
        var equal = body with { };

        var graph = remembering.Build(body);

        Assert.Same(graph, remembering.Build(body));
        Assert.Same(body, graph.MethodBody);
        Assert.Same(equal, remembering.Build(equal).MethodBody);
        Assert.Equal(2, graphs.Builds);
    }

    [Fact]
    public void AGraphsStacksAreFoundOnce()
    {
        var stacks = new CountingStacks();
        var remembering = new RememberingTypedStackValidator(stacks, new RecentResults<ControlFlowGraph, ValidatedControlFlowGraph>());
        var graph = CreateGraphBuilder().Build(Returning());
        var other = CreateGraphBuilder().Build(Returning());

        var validated = remembering.Validate(graph);

        Assert.Same(validated, remembering.Validate(graph));
        Assert.Same(graph, validated.Graph);
        Assert.Same(other, remembering.Validate(other).Graph);
        Assert.Equal(2, stacks.Validations);
    }

    [Fact]
    public void AllWhoAskForABuilderShareIt()
    {
        var graphs = new CountingGraphs();
        var factory = new RememberingControlFlowGraphBuilderFactory(graphs);
        var body = Returning();

        Assert.Same(factory.Create().Build(body), factory.Create().Build(body));
        Assert.Equal(1, graphs.Builds);
    }

    [Fact]
    public void AllWhoAskForAValidatorOfTheSameProgramShareIt()
    {
        var stacks = new CountingStacks();
        var factory = new RememberingTypedStackValidatorFactory(stacks);
        var program = new FakeProgram();
        var graph = CreateGraphBuilder().Build(Returning());

        Assert.Same(factory.Create(program, program, program).Validate(graph), factory.Create(program, program, program).Validate(graph));
        Assert.Equal(1, stacks.Validations);
    }

    [Fact]
    public void AnotherProgramHasAValidatorOfItsOwn()
    {
        var factory = new RememberingTypedStackValidatorFactory(new CountingStacks());
        var program = new FakeProgram();
        var other = new FakeProgram();
        var validator = factory.Create(program, program, program);

        Assert.NotSame(validator, factory.Create(other, program, program));
        validator = factory.Create(program, program, program);
        Assert.NotSame(validator, factory.Create(program, other, program));
        validator = factory.Create(program, program, program);
        Assert.NotSame(validator, factory.Create(program, program, other));
    }

    [Fact]
    public void EachCollaboratorIsRequired()
    {
        var graphs = new CountingGraphs();
        var stacks = new CountingStacks();

        Assert.Throws<ArgumentNullException>("graphs", () => new RememberingControlFlowGraphBuilder(null!, new RecentResults<CilMethodBody, ControlFlowGraph>()));
        Assert.Throws<ArgumentNullException>("recent", () => new RememberingControlFlowGraphBuilder(graphs, null!));
        Assert.Throws<ArgumentNullException>("graphs", () => new RememberingControlFlowGraphBuilderFactory(null!));
        Assert.Throws<ArgumentNullException>("stacks",
            () => new RememberingTypedStackValidator(null!, new RecentResults<ControlFlowGraph, ValidatedControlFlowGraph>()));
        Assert.Throws<ArgumentNullException>("recent", () => new RememberingTypedStackValidator(stacks, null!));
        Assert.Throws<ArgumentNullException>("stacks", () => new RememberingTypedStackValidatorFactory(null!));
    }

    private static CilMethodBody Returning() => Body(CliValueKind.Void, 8, [], I(0, CilOperation.Return));

    private sealed class CountingGraphs : IControlFlowGraphBuilder, IControlFlowGraphBuilderFactory
    {
        public int Builds { get; private set; }

        public ControlFlowGraph Build(CilMethodBody methodBody)
        {
            Builds++;
            return CreateGraphBuilder().Build(methodBody);
        }

        public IControlFlowGraphBuilder Create() => this;
    }

    private sealed class CountingStacks : ITypedStackValidator, ITypedStackValidatorFactory
    {
        public int Validations { get; private set; }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
        {
            Validations++;
            return CreateValidator(new FakeProgram()).Validate(graph);
        }

        public ITypedStackValidator Create(ITypeRepository types, IFieldRepository fields, IMethodRepository methods) => this;
    }
}
