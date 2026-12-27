// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;

public sealed class SplitPathFusionsTests
{
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private readonly List<string> _steps = [];
    private readonly Rounds _fusions;
    private readonly Rounds _splitFusions;
    private readonly Rounds _exposing;
    private readonly Paths _paths;

    public SplitPathFusionsTests() => (_fusions, _splitFusions, _exposing, _paths) =
        (new("fuse", _steps), new("fuse split", _steps), new("expose", _steps), new(_steps));

    private static CilMethodBody Code() => Body(new CilBuilder().Return()) with { MethodInstance = Root };

    private IEnumerable<CilMethodBody> Attempt() =>
        new SplitPathFusions(_fusions, _splitFusions, _exposing, _paths, Graphs, ValidatedStacks.Create()).Attempt(Root, Code());

    [Fact]
    public void ABodyWithNothingToSplitIsFusedOnce()
    {
        Assert.Single(Attempt());
        Assert.Equal(["fuse", "expose", "split"], _steps);
    }

    [Fact]
    public void EachSplitIsFused()
    {
        _paths.Splits = 2;

        Assert.Equal(3, Attempt().Count());
        Assert.Equal(["fuse", "expose", "split", "fuse split", "expose", "split", "fuse split", "expose", "split"], _steps);
    }

    [Fact]
    public void AnAttemptNotAskedForIsNotMade()
    {
        _paths.Splits = 2;

        Assert.NotNull(Attempt().First());
        Assert.Equal(["fuse"], _steps);
    }

    [Fact]
    public void TheSplitsAreBounded()
    {
        _paths.Splits = 100;

        Assert.Equal(1 + SplitPathFusions.MaximumSplits, Attempt().Count());
    }

    // Before anything is asked for.
    [Fact]
    public void EveryArgumentIsRequired()
    {
        var stacks = ValidatedStacks.Create();
        Assert.Throws<ArgumentNullException>(() => new SplitPathFusions(null!, _splitFusions, _exposing, _paths, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new SplitPathFusions(_fusions, null!, _exposing, _paths, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new SplitPathFusions(_fusions, _splitFusions, null!, _paths, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new SplitPathFusions(_fusions, _splitFusions, _exposing, null!, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new SplitPathFusions(_fusions, _splitFusions, _exposing, _paths, null!, stacks));
        Assert.Throws<ArgumentNullException>(() => new SplitPathFusions(_fusions, _splitFusions, _exposing, _paths, Graphs, null!));
        var fusions = new SplitPathFusions(_fusions, _splitFusions, _exposing, _paths, Graphs, stacks);
        Assert.Throws<ArgumentNullException>(() => fusions.Attempt(null!, Code()));
        Assert.Throws<ArgumentNullException>(() => fusions.Attempt(Root, null!));
    }

    private sealed class Rounds(string name, List<string> steps) : IInliningRounds
    {
        public CilMethodBody Inline(ManagedMethodBody method)
        {
            steps.Add(name);
            return method.Body;
        }
    }

    private sealed class Paths(List<string> steps) : IObjectPathSplitter
    {
        public int Splits { get; set; }

        public CilMethodBody Split(CilMethodBody body)
        {
            steps.Add("split");
            return Splits-- > 0 ? Code() : body;
        }
    }
}
