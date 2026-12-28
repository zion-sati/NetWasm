// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ReachableMethods.ReachableFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ReachableMethods;

// What the comparisons with typeof add to an analysis: the types required with the method, each comparison's group, and the
// group of each instruction a comparison guards.
public sealed class TypeSwitchFactsBuilderTests
{
    private static readonly CliTypeIdentity B = Type("B");
    private static readonly CliTypeIdentity D = Type("D");
    private static readonly CliTypeIdentity E = Type("E");
    private static readonly CliTypeIdentity T = Type("T");
    private static readonly CliTypeIdentity U = Type("U");
    private static readonly CliTypeIdentity V = Type("V");
    private static readonly CliTypeIdentity W = Type("W");
    private static readonly ReachabilityExceptionRequirement NullReference = new(ManagedExceptionKind.NullReference, null);

    private readonly TypeSwitchFactsBuilder _builder = new();

    private static readonly ImmutableDictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> NoGuarded =
        ImmutableDictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>>.Empty;

    private static GroupedExceptions Grouped(int groups) => new(
        [.. Enumerable.Range(0, groups + 1).Select(_ => ImmutableArray<ReachabilityExceptionRequirement>.Empty)],
        [.. Enumerable.Range(0, groups + 1).Select(_ => ImmutableArray<CilExceptionRegion>.Empty)]);

    [Fact]
    public void WithoutAPartitionTheUnguardedRemovalsAreRequiredAndNothingElseIsAdded()
    {
        var facts = _builder.Build(Straight(2), null, Facts(), Grouped(0), new([B], NoGuarded));

        Assert.Equal([B], facts.RequiredTypes);
        Assert.Empty(facts.Groups);
        Assert.Empty(facts.Offsets);
    }

    [Fact]
    public void WithoutAPartitionWhatOnlyGuardedCodeConstructedIsRequiredToo()
    {
        var guarded = NoGuarded.Add(V, [E]).Add(W, [E, D]);

        var facts = _builder.Build(Straight(2), null, Facts(), Grouped(0), new([B], guarded));

        Assert.Equal([B, E, D], facts.RequiredTypes);
    }

    [Fact]
    public void WhatOnlyGuardedCodeConstructedIsRequiredByTheComparedTypesName()
    {
        var types = Enumerable.Range(0, 20).Select(index => Type($"Compared{index:D2}")).ToArray();
        var guarded = types.ToImmutableDictionary(static type => type, static type => ImmutableArray.Create(type));

        var facts = _builder.Build(Straight(2), null, Facts(), Grouped(0), new([], guarded));

        Assert.Equal(types, facts.RequiredTypes);
    }

    [Fact]
    public void EachComparisonIsAGroupWithItsOwnFactsExceptionsAndRegions()
    {
        var region = new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null);
        var grouped = new GroupedExceptions(
            [[], [NullReference], [], []],
            [[], [], [region], []]);
        var partition = new TypeSwitchPartition([new(Site(T), -1), new(Site(T), 0), new(Site(U), 0)], [0, 1, 2, 3]);
        var instructions = Facts(null, null, [Facts([D]), Facts([E]), Facts([B])]);

        var facts = _builder.Build(Straight(4), partition, instructions, grouped, new([], NoGuarded));

        Assert.Equal(3, facts.Groups.Length);
        Assert.Same(partition.Groups[0].Site, facts.Groups[0].Site);
        Assert.Equal(-1, facts.Groups[0].Parent);
        Assert.Equal(0, facts.Groups[1].Parent);
        Assert.Same(instructions.Guarded[0], facts.Groups[0].Instructions);
        Assert.Same(instructions.Guarded[2], facts.Groups[2].Instructions);
        Assert.Equal([NullReference], facts.Groups[0].Exceptions);
        Assert.Empty(facts.Groups[1].Exceptions);
        Assert.Equal([region], facts.Groups[1].Regions);
        Assert.Empty(facts.Groups[2].Regions);
    }

    [Fact]
    public void ATypeOnlyGuardedCodeConstructedGoesWithTheFirstGroupThatComparesWithIt()
    {
        var partition = new TypeSwitchPartition([new(Site(T), -1), new(Site(T), -1), new(Site(U), -1)], [0, 1, 2, 3]);
        var guarded = NoGuarded.Add(T, [D]).Add(V, [E]);

        var facts = _builder.Build(Straight(4), partition, Facts(null, null, [Facts(), Facts(), Facts()]), Grouped(3), new([B], guarded));

        Assert.Equal([D], facts.Groups[0].RequiredTypes);
        Assert.Empty(facts.Groups[1].RequiredTypes);
        Assert.Empty(facts.Groups[2].RequiredTypes);
        Assert.Equal([B, E], facts.RequiredTypes);
    }

    [Fact]
    public void EachInstructionAComparisonGuardsIsNumberedByItsGroup()
    {
        var partition = new TypeSwitchPartition([new(Site(T), -1), new(Site(U), -1)], [0, 1, 0, 2]);

        var facts = _builder.Build(Straight(4), partition, Facts(null, null, [Facts(), Facts()]), Grouped(2), new([], NoGuarded));

        Assert.Equal(new Dictionary<int, int> { [1] = 0, [3] = 1 }, facts.Offsets);
    }

    [Fact]
    public void RejectsMissingInput()
    {
        var body = Straight(2);
        var removed = new RemovedConstructions([], NoGuarded);

        Assert.Throws<ArgumentNullException>(() => _builder.Build(null!, null, Facts(), Grouped(0), removed));
        Assert.Throws<ArgumentNullException>(() => _builder.Build(body, null, null!, Grouped(0), removed));
        Assert.Throws<ArgumentNullException>(() => _builder.Build(body, null, Facts(), null!, removed));
        Assert.Throws<ArgumentNullException>(() => _builder.Build(body, null, Facts(), Grouped(0), null!));
    }
}
