// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.TerminalFrames.TerminalFrameFixture;

namespace NetWasm.Compiler.Wasm.Tests.BlockFrameAddresses;

public sealed class BlockFrameAddressPlannerTests
{
    private static readonly StructuredSequence Straight = Sequence(Code(0), Code(1), Code(2));
    private static readonly BlockFrameAddressPlanner Planner = new(new FrameLocalUseReader(), new PublishedLocalReader(), new StructuredLoopDepthMeasurer());

    private static CilInstruction Use(int offset, int local) => I(offset, CilOperation.LoadLocalAddress, new CilOperand.Index(local));

    private static string Plan(StructuredSequence body, ValueFrameLayout layout, CilInstruction[] entry, CilInstruction[] first,
        CilInstruction[] second, FilterEnvironmentLayout? filters = null, MethodRootMap? roots = null)
    {
        var plan = Planner.Plan(Method(body, Block(0, Flow(1), entry), Block(1, Flow(2), first), Block(2, Return(), second)),
            layout, roots ?? Roots(), filters ?? FilterEnvironmentLayout.Empty);
        Assert.Equal(plan.LocalsByBlock.Values.SelectMany(locals => locals).Order(), plan.Locals.Order());
        return string.Join(" ", plan.LocalsByBlock.OrderBy(pair => pair.Key.Value)
            .Select(pair => $"{pair.Key.Value}:{string.Join(",", pair.Value)}"));
    }

    [Fact]
    public void ALocalOneBlockUsesIsSetThere() =>
        Assert.Equal("1:0,2 2:1", Plan(Straight, Layout(locals: new() { [0] = 0, [1] = 16, [2] = 32 }),
            [], [Use(10, 2), Use(11, 0), Use(12, 2)], [Use(20, 1)]));

    [Fact]
    public void ALocalOfTheEntryBlockOrOfTwoBlocksStaysAtEntry() =>
        Assert.Equal("", Plan(Straight, Layout(locals: new() { [0] = 0, [1] = 16 }),
            [Use(0, 0)], [Use(10, 1)], [Use(20, 1), Use(21, 1)]));

    // Set in the loop, it would be computed again on every pass.
    [Fact]
    public void ALocalOfALoopStaysAtEntry() =>
        Assert.Equal("2:1", Plan(
            Sequence(Code(0), new StructuredLoop(null, true, Sequence(Code(1)), StructuredSequence.Empty, StructuredSequence.Empty), Code(2)),
            Layout(locals: new() { [0] = 0, [1] = 16 }), [], [Use(10, 0)], [Use(20, 1)]));

    // A protected region's block is its group's: the body does not list it.
    [Fact]
    public void ALocalOfABlockTheBodyDoesNotListStaysAtEntry() =>
        Assert.Equal("2:1", Plan(Sequence(Code(0), Code(2)), Layout(locals: new() { [0] = 0, [1] = 16 }),
            [], [Use(10, 0)], [Use(20, 1)]));

    [Fact]
    public void AScalarsAndAnUnframedLocalsUsesAreIgnored() =>
        Assert.Equal("2:1", Plan(Straight, Layout(scalars: [0], locals: new() { [0] = 0, [1] = 16 }),
            [], [Use(10, 0), Use(11, 5)], [Use(20, 1)]));

    [Fact]
    public void AMethodWithoutFramedStructLocalsHasNoPlan() =>
        Assert.Equal("", Plan(Straight, Layout(scalars: [0], locals: new() { [0] = 0 }), [], [Use(10, 0)], []));

    // The safepoint at 20 reads local 0's references through its address, on a path that may have skipped block 1.
    [Fact]
    public void ALocalAnotherBlocksSafepointPublishesStaysAtEntry() =>
        Assert.Equal("1:1", Plan(Straight, Layout(locals: new() { [0] = 0, [1] = 16 }), [], [Use(10, 0), Use(11, 1)],
            [I(20, CilOperation.Nop)], roots: Roots(1, Point(11, new RootSource(RootSourceKind.Local, 1, 0)),
                Point(20, new RootSource(RootSourceKind.Local, 0, 8)))));

    // A filter reads captured locals from the method's frame.
    [Fact]
    public void AMethodWithAFilterKeepsItsAddressesAtEntry() =>
        Assert.Equal("", Plan(Straight, Layout(locals: new() { [0] = 0 }), [], [Use(10, 0)], [],
            FilterEnvironmentLayout.Empty with { Size = 16 }));

    [Fact]
    public void AMethodOfOneBlockHasNoPlan() =>
        Assert.Same(BlockFrameAddressPlan.Empty, Planner.Plan(Method(Sequence(Code(0)), Block(0, Return(), Use(0, 0))),
            Layout(locals: new() { [0] = 0 }), Roots(), FilterEnvironmentLayout.Empty));

    [Fact]
    public void MissingInputsAreRejected()
    {
        var method = Method(Sequence(Code(0)), Block(0, Return()));
        Assert.Throws<ArgumentNullException>(() => new BlockFrameAddressPlanner(null!, new PublishedLocalReader(), new StructuredLoopDepthMeasurer()));
        Assert.Throws<ArgumentNullException>(() => new BlockFrameAddressPlanner(new FrameLocalUseReader(), null!, new StructuredLoopDepthMeasurer()));
        Assert.Throws<ArgumentNullException>(() => new BlockFrameAddressPlanner(new FrameLocalUseReader(), new PublishedLocalReader(), null!));
        Assert.Throws<ArgumentNullException>(() => Planner.Plan(null!, Layout(), Roots(), FilterEnvironmentLayout.Empty));
        Assert.Throws<ArgumentNullException>(() => Planner.Plan(method, null!, Roots(), FilterEnvironmentLayout.Empty));
        Assert.Throws<ArgumentNullException>(() => Planner.Plan(method, Layout(), null!, FilterEnvironmentLayout.Empty));
        Assert.Throws<ArgumentNullException>(() => Planner.Plan(method, Layout(), Roots(), null!));
    }
}
