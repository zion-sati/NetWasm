// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Outlining;
using NetWasm.Compiler.Wasm.Outlining.Regions;
using static NetWasm.Compiler.Wasm.Tests.Outlining.OutliningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

public sealed class TailRegionPlannerTests
{
    private const byte I32 = 0x7F;
    private const byte ExternalReference = 0x6F;
    private readonly byte[] _body = Body(Locals(I32, I32), Block, Get(0), Set(1), End, Get(1));

    [Fact]
    public void ARegionThatOnlyReturnsGivesNothingBack()
    {
        var plan = Plan(new(1, [0], false, false), Flow(inputs: [0], used: [0, 1], written: [1], returns: true), reads: [1, 1, 0]);

        Assert.Equal(1, plan.Depth);
        Assert.Equal([0], plan.Inputs);
        Assert.Empty(plan.Outputs);
        Assert.Equal([1], plan.Locals);
        Assert.True(plan.Returns);
        Assert.Empty(plan.Exits);
        Assert.False(plan.FallsThrough);
    }

    [Fact]
    public void ALocalTheBodyReadsAfterAWayOutIsAnOutputAndAnInput()
    {
        // Local 1 is read outside the region; local 2 only inside it.
        var plan = Plan(new(1, [0], false, false), Flow(inputs: [0], used: [0, 1, 2], written: [1, 2],
            readsInside: new() { [2] = 1 }, exits: [0]), reads: [1, 1, 1]);

        Assert.Equal([0, 1], plan.Inputs);
        Assert.Equal([1], plan.Outputs);
        Assert.Equal([2], plan.Locals);
        Assert.Equal([0], plan.Exits);
    }

    [Fact]
    public void FallingIntoABlocksEndIsAWayOutAndIntoTheBodysAReturn()
    {
        var out1 = Plan(new(1, [0], false, true), Flow());
        var out0 = Plan(new(0, [], false, true), Flow());

        Assert.True(out1.FallsThrough);
        Assert.Equal([0], out1.Exits);
        Assert.False(out1.Returns);
        Assert.True(out0.Returns);
        Assert.Empty(out0.Exits);
    }

    [Fact]
    public void FallingOutOfALoopOrWithValuesFails()
    {
        Assert.Contains("falls out of a loop's body", Failure(new(1, [0], false, true), Flow(),
            Body(Locals(), [0x03, 0x40], Get(0), [0x1A], End, Get(0))), StringComparison.Ordinal);
        Assert.Contains("falls out of its block with values", Failure(new(1, [0], false, true), Flow(),
            Body(Locals(), [0x02, 0x7F], Get(0), End)), StringComparison.Ordinal);
    }

    [Fact]
    public void AWriteInsideATryTheBodyReadsFailsUnlessNoHandlerReadsIt()
    {
        var bounds = new TailRegionBounds(1, [0], true, false);

        Assert.Contains("writes local 1 inside a try", Failure(bounds, Flow(written: [1], returns: true), _body),
            StringComparison.Ordinal);
        Assert.Empty(Plan(bounds, Flow(written: [1], returns: true), region: Region(1, 2, ignoreWrites: true)).Outputs);
        Assert.Empty(Plan(bounds, Flow(returns: true)).Outputs);
    }

    [Fact]
    public void ATailCallThatWouldReturnMoreFails()
    {
        Assert.True(Plan(new(1, [0], false, false), Flow(returns: true, tailCalls: true)).Returns);
        Assert.Contains("tail-calls, but returns more", Failure(new(1, [0], false, false),
            Flow(exits: [0], returns: true, tailCalls: true), _body), StringComparison.Ordinal);
        Assert.Contains("tail-calls, but returns more", Failure(new(1, [0], false, false),
            Flow(written: [1], exits: [0], returns: true, tailCalls: true), _body), StringComparison.Ordinal);
    }

    [Fact]
    public void ALocalThatCannotPassFails() => Assert.Contains("passes local 1 of type 0x6f, no number or vector",
        Failure(new(0, [], false, false), Flow(inputs: [1]), Body(Locals(ExternalReference), Get(0))), StringComparison.Ordinal);

    [Fact]
    public void RejectsAMissingCollaborator()
    {
        var reader = new Fixed(new(0, [], false, false), Flow());
        Assert.Throws<ArgumentNullException>(() => new TailRegionPlanner(null!, reader));
        Assert.Throws<ArgumentNullException>(() => new TailRegionPlanner(reader, null!));
    }

    private WasmOutlinePlan Plan(TailRegionBounds bounds, TailRegionFlow flow, int[]? reads = null, WasmOutlineRegion? region = null) =>
        Plan(bounds, flow, _body, reads, region);

    private static WasmOutlinePlan Plan(TailRegionBounds bounds, TailRegionFlow flow, byte[] body, int[]? reads = null,
        WasmOutlineRegion? region = null)
    {
        var reader = new Fixed(bounds, flow);
        return new TailRegionPlanner(reader, reader).Plan(new(Read(body), reads ?? [1, 1, 1], new bool[3]), region ?? Region(1, 2));
    }

    private static string Failure(TailRegionBounds bounds, TailRegionFlow flow, byte[] body) =>
        Assert.Throws<InvalidOperationException>(() => Plan(bounds, flow, body)).Message;

    private static TailRegionFlow Flow(int[]? inputs = null, int[]? used = null, int[]? written = null,
        Dictionary<int, int>? readsInside = null, int[]? exits = null, bool returns = false, bool tailCalls = false) =>
        new([.. inputs ?? []], [.. used ?? []], [.. written ?? []], readsInside ?? [], [.. exits ?? []], returns, tailCalls);

    private sealed class Fixed(TailRegionBounds bounds, TailRegionFlow flow) : ITailRegionBoundsReader, ITailRegionFlowReader
    {
        public TailRegionBounds Read(WasmBody body, WasmOutlineRegion region) => bounds;

        public TailRegionFlow Read(OutlineBodyState state, WasmOutlineRegion region, TailRegionBounds bounds) => flow;
    }
}
