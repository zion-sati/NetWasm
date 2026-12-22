// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// Each loop of the forest within the budget, by header, with its blocks and its inner loops' and whether it and every
// loop inside it finishes; each loop proven once.
public sealed class LoopFinishReaderTests
{
    [Fact]
    public void CountedLoopFinishes()
    {
        var method = Method(new CilBuilder().Loop(0, static inner => inner).Op(CilOperation.LoadInt32, 0).Return());

        var finish = Assert.Single(Read(new LoopFinishReaderFactory().Create(new Calls()), method));

        Assert.True(finish.Value.Finishes);
        Assert.Equal(finish.Key, finish.Value.Loop.Header);
    }

    [Fact]
    public void LoopOnAnUnchangedArgumentDoesNotFinish()
    {
        var method = Method(new CilBuilder().Label("test").Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "test")
            .Op(CilOperation.LoadInt32, 0).Return());

        Assert.False(Assert.Single(Read(new LoopFinishReaderFactory().Create(new Calls()), method)).Value.Finishes);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void OuterLoopFinishesWhenItAndItsInnerLoopDo(bool inner, bool outer, bool expected)
    {
        var method = Method(new CilBuilder().Loop(0, static code => code.Loop(1, static code => code)).Op(CilOperation.LoadInt32, 0).Return());
        var forest = Forest(method);
        var (innerNest, outerNest) = (forest.Nests[0], forest.Nests[1]);
        var prover = new Prover(new() { [innerNest.Header] = inner, [outerNest.Header] = outer });

        var finishes = new LoopFinishReader(prover, Ranges()).Read(method, LoopFixture.Validated(method), forest);

        Assert.Equal(inner, finishes[innerNest.Header].Finishes);
        Assert.Equal(expected, finishes[outerNest.Header].Finishes);
        // Each loop is proven on its own, at most once, and not at all once a loop inside it may not end; the outer
        // loop's blocks hold the inner loop's, which are nested in it.
        Assert.Equal(inner ? [innerNest.Header, outerNest.Header] : [innerNest.Header], prover.Asked);
        var outerLoop = finishes[outerNest.Header].Loop;
        Assert.Superset(finishes[innerNest.Header].Loop.Blocks, outerLoop.Blocks);
        Assert.All(innerNest.Own, block => Assert.True(outerLoop.NestedBlocks.Contains(block)));
        Assert.All(outerNest.Own, block => Assert.False(outerLoop.NestedBlocks.Contains(block)));
    }

    [Fact]
    public void LoopsOverTheBudgetAreLeftOut()
    {
        var method = LoopFixture.Method(Nest(LoopFinishReader.MaximumNestHeight + 2));
        var forest = Forest(method);

        var finishes = new LoopFinishReader(new Prover([]), Ranges()).Read(method, LoopFixture.Validated(method), forest);

        Assert.Equal(LoopFinishReader.MaximumNestHeight, finishes.Count);
        Assert.All(forest.Nests, nest => Assert.Equal(nest.Height <= LoopFinishReader.MaximumNestHeight, finishes.ContainsKey(nest.Header)));
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var method = Method(new CilBuilder().Op(CilOperation.LoadInt32, 0).Return());
        var forest = Forest(method);
        var validated = LoopFixture.Validated(method);
        var reader = new LoopFinishReader(new Prover([]), Ranges());

        Assert.Throws<ArgumentNullException>(() => new LoopFinishReader(null!, Ranges()));
        Assert.Throws<ArgumentNullException>(() => new LoopFinishReader(new Prover([]), null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, validated, forest));
        Assert.Throws<ArgumentNullException>(() => reader.Read(method, null!, forest));
        Assert.Throws<ArgumentNullException>(() => reader.Read(method, validated, null!));
        Assert.Throws<ArgumentNullException>(() => new LoopFinishReaderFactory().Create(null!));
    }

    // levels counted loops, each inside the one before and counting in a local of its own.
    internal static CilMethodBody Nest(int levels)
    {
        static CilBuilder Level(CilBuilder code, int level, int levels) =>
            level == levels ? code : code.Loop(level, inner => Level(inner, level + 1, levels));
        var body = LoopFixture.Body(Level(new CilBuilder(), 0, levels).Op(CilOperation.LoadInt32, 0).Return());
        ImmutableArray<CliTypeIdentity> locals = [.. Enumerable.Repeat(CliTypeIdentity.Primitive("i4", CliValueKind.I4), levels)];
        return body with { Locals = [.. locals.Select(static local => local.StackKind)], LocalSignatureTypes = locals };
    }

    private static LoopMethod Method(CilBuilder code) => LoopFixture.Method(LoopFixture.Body(code));

    private static LoopNestForest Forest(LoopMethod method) => new LoopNestForestBuilder().Build(method.Graph, method.Dominators)!;

    private static IReadOnlyDictionary<int, LoopFinish> Read(ILoopFinishReader reader, LoopMethod method) =>
        reader.Read(method, LoopFixture.Validated(method), Forest(method));

    private static ComparedValueRangesFactory Ranges() =>
        new(IntegerRangeAnalysisFactory.Create(new StackEffectResolver(new Calls()), NoDeclaredValueRanges.Instance));

    // Answers by loop header, false for one it was not given; records the headers it was asked about, in order.
    private sealed class Prover(Dictionary<int, bool> answers) : IFiniteLoopProver
    {
        public List<int> Asked { get; } = [];

        public bool Finishes(LoopMethod method, NaturalLoop loop, IComparedValueRanges compared)
        {
            Asked.Add(loop.Header);
            return answers.GetValueOrDefault(loop.Header);
        }
    }

    internal sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
