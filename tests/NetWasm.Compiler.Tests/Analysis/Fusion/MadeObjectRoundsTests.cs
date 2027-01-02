// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static Queries.QueryBodies;

// A nop makes an object here.
public sealed class MadeObjectRoundsTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ITypedStackValidator Stacks = ValidatedStacks.Create();
    private readonly Rounds _rounds = new();
    private readonly Rounds _fusions = new();
    private readonly List<int> _made = [];

    private MadeObjectRounds Made => new(_rounds, new Nops(), Fusions, Graphs, Stacks);

    private Rounds Fusions(int made)
    {
        _made.Add(made);
        return _fusions;
    }

    private static ManagedMethodBody Method(CilMethodBody body) => new(Root, Stacks.Validate(Graphs.Build(body)));

    [Fact]
    public void EachLineThatMakesAnObjectHasABudget()
    {
        _rounds.Left = Lined(new CilBuilder().Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.Nop).Op(CilOperation.LoadNull).Op(CilOperation.Pop).Return(), 4, 4, 9, 11, 12, 13);

        Assert.Same(_fusions.Left, Made.Inline(Method(Lined(new CilBuilder().Return(), 0))));
        Assert.Equal([2], _made);
        Assert.Same(_rounds.Left, _fusions.Given);
    }

    [Fact]
    public void WithoutOneTheRoundsAreAll()
    {
        Assert.Same(_rounds.Left, Made.Inline(Method(Lined(new CilBuilder().Return(), 0))));
        Assert.Empty(_made);
    }

    [Fact]
    public void ASettledBodyStays()
    {
        var body = Lined(new CilBuilder().Return(), 0);

        Assert.Same(body, new SettledRounds().Inline(Method(body)));
        Assert.Throws<ArgumentNullException>("method", () => new SettledRounds().Inline(null!));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var constructions = new Nops();

        Assert.Throws<ArgumentNullException>("rounds", () => new MadeObjectRounds(null!, constructions, Fusions, Graphs, Stacks));
        Assert.Throws<ArgumentNullException>("constructions", () => new MadeObjectRounds(_rounds, null!, Fusions, Graphs, Stacks));
        Assert.Throws<ArgumentNullException>("fusions", () => new MadeObjectRounds(_rounds, constructions, null!, Graphs, Stacks));
        Assert.Throws<ArgumentNullException>("graphs", () => new MadeObjectRounds(_rounds, constructions, Fusions, null!, Stacks));
        Assert.Throws<ArgumentNullException>("stacks", () => new MadeObjectRounds(_rounds, constructions, Fusions, Graphs, null!));
        Assert.Throws<ArgumentNullException>("method", () => Made.Inline(null!));
    }

    private sealed class Rounds : IInliningRounds
    {
        public CilMethodBody Left { get; set; } = Lined(new CilBuilder().Return(), 0);

        public CilMethodBody? Given { get; private set; }

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            Given = method.Body;
            return Left;
        }
    }

    private sealed class Nops : IReplaceableConstructionReader
    {
        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            instruction.Operation == CilOperation.Nop ? new(Root.DeclaringType, Root, []) : null;
    }
}
