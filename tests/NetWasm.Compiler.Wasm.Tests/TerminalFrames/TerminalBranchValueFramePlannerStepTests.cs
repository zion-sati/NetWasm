// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.TerminalFrames;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.TerminalFrames.TerminalFrameFixture;

namespace NetWasm.Compiler.Wasm.Tests.TerminalFrames;

public sealed class TerminalBranchValueFramePlannerStepTests
{
    // Regions of one block each; the placer plans only at the index told.
    private sealed class Parts : IFrameMoveEligibilityDecider, IStructuredRegionBlockCollector, IFrameUseFinder,
        IRootedSafepointFinder, ITerminalBranchPlacer
    {
        public static readonly TerminalBranchValueFramePlan Plan = new(Owner(9), Sequence(), Sequence(), true, []);

        public bool Eligible { get; init; } = true;
        public int Unsupported { get; init; } = -1;
        public int[]? Required { get; init; } = [];
        public int[]? Rooted { get; init; } = [];
        public int PlanAt { get; init; } = -1;
        public List<int> Placed { get; } = [];

        public bool Decide(StructuredMethod method, ValueFrameLayout layout, MethodRootMap roots, bool copyTails) => Eligible;

        public bool Collect(StructuredRegion region, HashSet<StructuredBlockId> blocks)
        {
            var id = ((StructuredCode)region).Occurrence.Block;
            blocks.Add(id);
            return id.Value != Unsupported;
        }

        public IReadOnlySet<StructuredBlockId>? Find(StructuredMethod method, ValueFrameLayout layout,
            IReadOnlySet<StructuredBlockId> blocks) => Required is null ? null : Set(Required);

        public RootedSafepoints? Find(StructuredMethod method, MethodRootMap roots, IReadOnlySet<StructuredBlockId> blocks) =>
            Rooted is null ? null : new([], new Dictionary<int, StructuredBlockId>(), Set(Rooted));

        public TerminalBranchValueFramePlan? Place(TerminalFrameFacts facts, int at)
        {
            Assert.Equal(4, facts.RegionBlocks.Length);
            Placed.Add(at);
            return at == PlanAt ? Plan : null;
        }
    }

    private static readonly StructuredMethod Run = Method(Sequence(Code(1), Code(2), Code(3), Code(4)), Block(1, Return()));

    private static TerminalBranchValueFramePlan? Plan(Parts parts) =>
        new TerminalBranchValueFramePlanner(parts, parts, parts, parts, parts).Plan(Run, Layout(), Roots(), true);

    [Theory]
    [InlineData(new[] { 3 }, new int[0], new[] { 2, 0 })]
    [InlineData(new int[0], new[] { 2 }, new[] { 1, 0 })]
    [InlineData(new[] { 4 }, new int[0], new[] { 0 })]
    [InlineData(new[] { 1 }, new int[0], new[] { 0 })]
    [InlineData(new int[0], new int[0], new[] { 0 })]
    public void TriesTheFirstRegionThatNeedsAFrameThenTheEntry(int[] required, int[] rooted, int[] tried)
    {
        var parts = new Parts { Required = required, Rooted = rooted };

        Assert.Null(Plan(parts));
        Assert.Equal(tried, parts.Placed);
    }

    [Fact]
    public void KeepsTheDeeperPlacement()
    {
        var parts = new Parts { Required = [3], PlanAt = 2 };

        Assert.Same(Parts.Plan, Plan(parts));
        Assert.Equal([2], parts.Placed);
    }

    [Fact]
    public void PlacesNothingWhereAStepDeclines()
    {
        Parts[] declining =
        [
            new() { Eligible = false, PlanAt = 0 },
            new() { Unsupported = 3, PlanAt = 0 },
            new() { Required = null, PlanAt = 0 },
            new() { Rooted = null, PlanAt = 0 },
        ];

        Assert.All(declining, parts =>
        {
            Assert.Null(Plan(parts));
            Assert.Empty(parts.Placed);
        });
    }

    [Fact]
    public void TheFactoryComposesThePlanner()
    {
        var method = Method(Sequence(If(1, Sequence(Code(2)), Sequence(Code(3))), Code(4)),
            [CliTypeIdentity.FromStackKind(CliValueKind.I4)],
            Block(1, Condition(10)),
            Block(2, Flow(4), I(20, CilOperation.LoadLocalAddress, new CilOperand.Index(0)), I(21, CilOperation.Pop)),
            Block(3, Flow(4)), Block(4, Return()));
        var planner = TerminalBranchValueFramePlannerFactory.Create(CreateArgumentSignatureTypes(new FakeProgram()));

        var plan = planner.Plan(method, Layout(locals: new() { [0] = 0 }), Roots(), true)!;

        Assert.True(plan.FramedWhenTrue);
        Assert.Equal(("2,4", "3,4"), (Show(plan.WhenTrue), Show(plan.WhenFalse)));
    }

    [Fact]
    public void RejectsMissingCollaboratorsAndArguments()
    {
        var p = new Parts();
        Assert.Throws<ArgumentNullException>(() => new TerminalBranchValueFramePlanner(null!, p, p, p, p));
        Assert.Throws<ArgumentNullException>(() => new TerminalBranchValueFramePlanner(p, null!, p, p, p));
        Assert.Throws<ArgumentNullException>(() => new TerminalBranchValueFramePlanner(p, p, null!, p, p));
        Assert.Throws<ArgumentNullException>(() => new TerminalBranchValueFramePlanner(p, p, p, null!, p));
        Assert.Throws<ArgumentNullException>(() => new TerminalBranchValueFramePlanner(p, p, p, p, null!));
        var planner = new TerminalBranchValueFramePlanner(p, p, p, p, p);
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, Layout(), Roots(), true));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Run, null!, Roots(), true));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(Run, Layout(), null!, true));
    }
}
