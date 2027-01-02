// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;

public sealed class PathSplitFusionsTests
{
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private readonly List<string> _steps = [];
    private readonly Rounds _fusions;
    private readonly Rounds _exposing;
    private readonly Rounds _settling;
    private readonly Rounds _passing;
    private readonly Paths _paths;

    public PathSplitFusionsTests() => (_fusions, _exposing, _settling, _passing, _paths) =
        (new("fuse", _steps), new("expose", _steps), new("settle", _steps), new("pass", _steps), new(_steps));

    private static CilMethodBody Code() => Body(new CilBuilder().Return()) with { MethodInstance = Root };

    private IEnumerable<CilMethodBody> Attempt() =>
        new PathSplitFusions(_fusions, _exposing, _settling, _passing, _paths, Graphs, ValidatedStacks.Create()).Attempt(Root, Code());

    [Fact]
    public void ABodyWithNothingToSplitIsNotFused()
    {
        Assert.Empty(Attempt());
        Assert.Equal(["expose", "split", "pass"], _steps);
    }

    // The calls bring nothing that meets.
    [Fact]
    public void ABodyWithNothingToSplitAfterTheCallsIsNotFused()
    {
        _passing.Changes = true;

        Assert.Empty(Attempt());
        Assert.Equal(["expose", "split", "pass", "split"], _steps);
    }

    [Fact]
    public void EachSplitIsFused()
    {
        _paths.Splits = 2;

        Assert.Equal(2, Attempt().Count());
        Assert.Equal(["expose", "split", "settle", "fuse", "expose", "split", "settle", "fuse", "expose", "split", "pass"], _steps);
    }

    // Where nothing meets yet, the calls an object is passed to may bring what does.
    [Fact]
    public void WhatAnObjectIsPassedToIsInlinedWhereNothingMeets()
    {
        _paths.Splits = 1;
        _paths.OnlyAfter = "pass";
        _passing.Changes = true;

        Assert.NotNull(Attempt().First());
        Assert.Equal(["expose", "split", "pass", "split", "settle", "fuse"], _steps);
    }

    [Fact]
    public void AnAttemptNotAskedForIsNotMade()
    {
        _paths.Splits = 2;

        Assert.NotNull(Attempt().First());
        Assert.Equal(["expose", "split", "settle", "fuse"], _steps);
    }

    [Fact]
    public void TheSplitsAreBounded()
    {
        _paths.Splits = 100;

        Assert.Equal(PathSplitFusions.MaximumSplits, Attempt().Count());
    }

    // Before anything is asked for.
    [Fact]
    public void EveryArgumentIsRequired()
    {
        var stacks = ValidatedStacks.Create();
        Assert.Throws<ArgumentNullException>(() => new PathSplitFusions(null!, _exposing, _settling, _passing, _paths, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new PathSplitFusions(_fusions, null!, _settling, _passing, _paths, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new PathSplitFusions(_fusions, _exposing, null!, _passing, _paths, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new PathSplitFusions(_fusions, _exposing, _settling, null!, _paths, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new PathSplitFusions(_fusions, _exposing, _settling, _passing, null!, Graphs, stacks));
        Assert.Throws<ArgumentNullException>(() => new PathSplitFusions(_fusions, _exposing, _settling, _passing, _paths, null!, stacks));
        Assert.Throws<ArgumentNullException>(() => new PathSplitFusions(_fusions, _exposing, _settling, _passing, _paths, Graphs, null!));
        var fusions = new PathSplitFusions(_fusions, _exposing, _settling, _passing, _paths, Graphs, stacks);
        Assert.Throws<ArgumentNullException>(() => fusions.Attempt(null!, Code()));
        Assert.Throws<ArgumentNullException>(() => fusions.Attempt(Root, null!));
    }

    private sealed class Rounds(string name, List<string> steps) : IInliningRounds
    {
        public bool Changes { get; set; }

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            steps.Add(name);
            return Changes ? Code() : method.Body;
        }
    }

    private sealed class Paths(List<string> steps) : IObjectPathSplitter
    {
        public int Splits { get; set; }

        public string? OnlyAfter { get; set; }

        public CilMethodBody Split(CilMethodBody body)
        {
            var ready = OnlyAfter is null || steps[^1] == OnlyAfter;
            steps.Add("split");
            return ready && Splits-- > 0 ? Code() : body;
        }
    }
}
