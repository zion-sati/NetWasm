// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ReachableMethods.ReachableFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ReachableMethods;

// A body's flow graph, built and its stacks validated.
public sealed class ManagedBodyValidatorTests
{
    private readonly Graphs _graphs = new();
    private readonly StackValidator _stacks = new();

    [Fact]
    public void BuildsTheGraphOfTheBodyAndValidatesIt()
    {
        var body = Straight(2);

        var managed = Create().Validate(Method, body);

        Assert.Same(body, _graphs.Received);
        Assert.Same(_graphs.Graph, managed.ControlFlow.Graph);
        Assert.Same(Method, managed.Method);
        Assert.Same(body, managed.Body);
    }

    [Fact]
    public void ABodyTheValidatorRejectsFailsAsItDoes()
    {
        var failure = new CompilerException(new(DiagnosticCode.InvalidCil, "invalid body"));
        _stacks.Failure = failure;

        Assert.Same(failure, Assert.Throws<CompilerException>(() => Create().Validate(Method, Straight(2))));
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        Assert.Throws<ArgumentNullException>(() => new ManagedBodyValidator(null!, _stacks));
        Assert.Throws<ArgumentNullException>(() => new ManagedBodyValidator(_graphs, null!));
        Assert.Throws<ArgumentNullException>(() => Create().Validate(null!, Straight(2)));
        Assert.Throws<ArgumentNullException>(() => Create().Validate(Method, null!));
    }

    private ManagedBodyValidator Create() => new(_graphs, _stacks);

    private sealed class Graphs : IControlFlowGraphBuilder
    {
        public CilMethodBody? Received { get; private set; }

        public ControlFlowGraph? Graph { get; private set; }

        public ControlFlowGraph Build(CilMethodBody methodBody)
        {
            Received = methodBody;
            return Graph = new ControlFlowGraphBuilderFactory().Create().Build(methodBody);
        }
    }

    private sealed class StackValidator : ITypedStackValidator
    {
        public CompilerException? Failure { get; set; }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) =>
            Failure is null
                ? new(graph, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty)
                : throw Failure;
    }
}
