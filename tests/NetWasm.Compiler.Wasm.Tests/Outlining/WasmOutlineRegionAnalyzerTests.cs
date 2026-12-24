// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Wasm.Outlining;
using NetWasm.Compiler.Wasm.Outlining.Regions;
using static NetWasm.Compiler.Wasm.Tests.Outlining.OutliningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

public sealed class WasmOutlineRegionAnalyzerTests
{
    private readonly Tails _tails = new();
    private readonly Drops _drops = new();

    [Fact]
    public void AMovedRegionIsPlannedAgainstTheBodysReads()
    {
        var body = Read(Body(Locals(I32), Get(0), Set(1), Get(1), Get(1), Return));
        var region = Region(0, 1);

        var plan = Assert.Single(Analyze(body, region));

        Assert.Same(_tails.Plans[0], plan);
        var (state, planned) = Assert.Single(_tails.Requests);
        Assert.Same(body, state.Body);
        Assert.Equal([1, 2], state.Reads);
        Assert.Equal([false, false], state.Written);
        Assert.Equal(region, planned);
        Assert.Equal([region], _drops.Regions);
    }

    [Fact]
    public void AKeptRegionPassesNothingAndLosesOnlyItsDrops()
    {
        var region = Region(1, 3, drop: 1, kind: WasmOutlineRegionKind.Kept);

        // The next region may start as soon as the kept one's dropped calls end.
        var plans = Analyze(Read(Body(Locals(), Block, Call, Get(0), Return, End, Get(0))), region, Region(2, 3));

        Assert.Equal(1, plans[0].Depth);
        Assert.Equal(region, plans[0].Region);
        Assert.Empty(plans[0].Inputs);
        Assert.Empty(plans[0].Outputs);
        Assert.Empty(plans[0].Locals);
        Assert.False(plans[0].Returns);
        Assert.Empty(plans[0].Exits);
        Assert.Single(_tails.Requests);
    }

    [Fact]
    public void ARegionThatStartsBeforeTheOneBeforeItEndsFails() =>
        Assert.Contains("overlaps the region before it", Assert.Throws<InvalidOperationException>(() =>
            Analyze(Read(Body(Locals(), Get(0), Return)), Region(0, 1), Region(1, 1))).Message, StringComparison.Ordinal);

    [Fact]
    public void ARegionOfAnUnknownKindFails() =>
        Assert.Contains("is of no kind", Assert.Throws<InvalidOperationException>(() =>
            Analyze(Read(Body(Locals(), Get(0), Return)), Region(0, 1, kind: (WasmOutlineRegionKind)9))).Message,
            StringComparison.Ordinal);

    [Fact]
    public void RejectsAMissingCollaboratorAndAMissingArgument()
    {
        Assert.Throws<ArgumentNullException>(() => new WasmOutlineRegionAnalyzer(null!, _tails));
        Assert.Throws<ArgumentNullException>(() => new WasmOutlineRegionAnalyzer(_drops, null!));
        var analyzer = new WasmOutlineRegionAnalyzer(_drops, _tails);
        Assert.Throws<ArgumentNullException>(() => analyzer.Analyze(null!, [], static _ => true));
        Assert.Throws<ArgumentNullException>(() => analyzer.Analyze(Read(Body(Locals())), [], null!));
    }

    private const byte I32 = 0x7F;

    private ImmutableArray<WasmOutlinePlan> Analyze(WasmBody body, params WasmOutlineRegion[] regions) =>
        new WasmOutlineRegionAnalyzer(_drops, _tails).Analyze(body, [.. regions], static _ => true);

    private sealed class Drops : IOutlineDropChecker
    {
        public List<WasmOutlineRegion> Regions { get; } = [];

        public void Check(WasmBody body, WasmOutlineRegion region, Func<uint, bool> takesAndReturnsNothing) =>
            Regions.Add(region);
    }

    private sealed class Tails : ITailRegionPlanner
    {
        public List<(OutlineBodyState State, WasmOutlineRegion Region)> Requests { get; } = [];

        public List<WasmOutlinePlan> Plans { get; } = [];

        public WasmOutlinePlan Plan(OutlineBodyState state, WasmOutlineRegion region)
        {
            Requests.Add((state, region));
            Plans.Add(new(region, 0, [], [], [], false, []));
            return Plans[^1];
        }
    }
}
