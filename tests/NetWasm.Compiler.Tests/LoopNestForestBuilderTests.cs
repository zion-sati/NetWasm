// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The loop nesting forest: innermost loops first, each with the loops directly inside it, its own blocks (header first)
// and its height; each block's innermost loop; none for an irreducible graph.
public sealed class LoopNestForestBuilderTests
{
    [Fact]
    public void MethodWithoutLoopsHasNoNests()
    {
        var forest = Build(new CilBuilder().Op(CilOperation.LoadInt32, 0).Return());

        Assert.NotNull(forest);
        Assert.Empty(forest.Nests);
        Assert.Empty(forest.Innermost);
    }

    [Fact]
    public void LoopInsideAnotherComesFirstAndIsItsChild()
    {
        var method = LoopFixture.Method(LoopFixture.Body(new CilBuilder().Loop(0, static outer => outer.Loop(1, static inner => inner))
            .Op(CilOperation.LoadInt32, 0).Return()));

        var forest = new LoopNestForestBuilder().Build(method.Graph, method.Dominators);

        Assert.NotNull(forest);
        Assert.Equal(2, forest.Nests.Length);
        var (inner, outer) = (forest.Nests[0], forest.Nests[1]);
        Assert.True(method.Dominators.Dominates(outer.Header, inner.Header));
        Assert.Equal((1, 2), (inner.Height, outer.Height));
        Assert.Empty(inner.Children);
        Assert.Same(inner, Assert.Single(outer.Children));
        Assert.Equal((inner.Header, outer.Header), (inner.Own[0], outer.Own[0]));
        Assert.Empty(inner.Own.Intersect(outer.Own));
        Assert.All(inner.Own, block => Assert.Same(inner, forest.Innermost[block]));
        Assert.All(outer.Own, block => Assert.Same(outer, forest.Innermost[block]));
        Assert.Equal(inner.Own.Length + outer.Own.Length, forest.Innermost.Count);
    }

    [Fact]
    public void SiblingLoopsAreSeparateNests()
    {
        var forest = Build(new CilBuilder().Loop(0, static inner => inner).Loop(1, static inner => inner)
            .Op(CilOperation.LoadInt32, 0).Return());

        Assert.NotNull(forest);
        Assert.Equal(2, forest.Nests.Length);
        Assert.All(forest.Nests, nest => Assert.Equal(1, nest.Height));
        Assert.All(forest.Nests, nest => Assert.Empty(nest.Children));
    }

    // Two ways into one cycle: neither block of it dominates the other.
    [Fact]
    public void IrreducibleGraphHasNoForest()
    {
        var forest = Build(new CilBuilder().Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "b")
            .Label("a").Op(CilOperation.LoadInt32, 0).Op(CilOperation.Pop)
            .Label("b").Local(CilOperation.LoadArgument, 1).Branch(CilOperation.BranchIfTrue, "a")
            .Op(CilOperation.LoadInt32, 0).Return());

        Assert.Null(forest);
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var method = LoopFixture.Method(LoopFixture.Body(new CilBuilder().Op(CilOperation.LoadInt32, 0).Return()));
        var builder = new LoopNestForestBuilder();

        Assert.Throws<ArgumentNullException>(() => builder.Build(null!, method.Dominators));
        Assert.Throws<ArgumentNullException>(() => builder.Build(method.Graph, null!));
    }

    private static LoopNestForest? Build(CilBuilder code)
    {
        var method = LoopFixture.Method(LoopFixture.Body(code));
        return new LoopNestForestBuilder().Build(method.Graph, method.Dominators);
    }
}
