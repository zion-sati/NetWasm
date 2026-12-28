// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

public sealed class NonNullBodyFlowTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ITypedStackValidator Stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator())
        .Create(new Repository(), new Repository(), new Repository());
    private static readonly NonNullBodyFlow BodyFlow = new(Graphs, Stacks, Flow());

    // An object argument of a copy is not null, nor is one the body itself says is not.
    [Fact]
    public void ACopysObjectArgumentIsNotNull()
    {
        var method = Method(1, returns: Void, parameters: [Object, Object, Object, Int32]) with
        {
            KnownArguments = KnownArgumentSet.Of([new(0, new KnownExactObject(Owner)), new(1, KnownNull.Instance), new(3, new KnownInt32(5))]),
        };
        var body = Body(method, [Arg(0), Branch(CilOperation.BranchIfTrue, 6), Arg(1), Branch(CilOperation.BranchIfTrue, 6),
            Arg(2), Branch(CilOperation.BranchIfTrue, 6), Ret()], nonNullArguments: [2]).Body;

        Assert.Equal([1, 5], BodyFlow.Solve(body, method).ProvenTests.ToArray());
    }

    [Fact]
    public void AMethodThatIsNoCopySaysNothingOfItsArguments()
    {
        var method = Method(1, returns: Void, parameters: [Object]);
        var body = Body(method, [Arg(0), Branch(CilOperation.BranchIfTrue, 2), Ret()]).Body;

        Assert.Empty(BodyFlow.Solve(body, method).ProvenTests);
    }

    // The graph and the stacks are kept by body, so a rule that changes nothing leaves them for the next.
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void ABodyThatSaysAllThatIsKnownIsReadAsItIs(bool says, bool known)
    {
        var graphs = new AskedGraphBuilder(Graphs);
        var method = Method(1, returns: Void, parameters: [Object]);
        if (known) method = method with { KnownArguments = KnownArgumentSet.Of([new(0, new KnownExactObject(Owner))]) };
        var body = Body(method, [Arg(0), Branch(CilOperation.BranchIfTrue, 2), Ret()], nonNullArguments: says ? [0] : []).Body;

        Assert.Equal(says || known ? 1 : 0, new NonNullBodyFlow(graphs, Stacks, Flow()).Solve(body, method).ProvenTests.Length);

        var asked = Assert.Single(graphs.Asked);
        Assert.Equal(says || !known, ReferenceEquals(body, asked));
        Assert.Equal(says || known ? [0] : [], asked.NonNullArguments);
    }

    private sealed class AskedGraphBuilder(IControlFlowGraphBuilder graphs) : IControlFlowGraphBuilder
    {
        public List<CilMethodBody> Asked { get; } = [];

        public ControlFlowGraph Build(CilMethodBody methodBody)
        {
            Asked.Add(methodBody);
            return graphs.Build(methodBody);
        }
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var method = Method(1, returns: Void);
        var body = Body(method, [Ret()]).Body;

        Assert.Throws<ArgumentNullException>(() => new NonNullBodyFlow(null!, Stacks, Flow()));
        Assert.Throws<ArgumentNullException>(() => new NonNullBodyFlow(Graphs, null!, Flow()));
        Assert.Throws<ArgumentNullException>(() => new NonNullBodyFlow(Graphs, Stacks, null!));
        Assert.Throws<ArgumentNullException>(() => BodyFlow.Solve(null!, method));
        Assert.Throws<ArgumentNullException>(() => BodyFlow.Solve(body, null!));
    }
}
