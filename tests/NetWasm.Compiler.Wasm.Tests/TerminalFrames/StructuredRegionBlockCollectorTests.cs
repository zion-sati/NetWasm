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

public sealed class StructuredRegionBlockCollectorTests
{
    private static string? Collect(StructuredRegion region)
    {
        var blocks = new HashSet<StructuredBlockId>();
        return new StructuredRegionBlockCollector().Collect(region, blocks) ? Show(blocks) : null;
    }

    [Fact]
    public void CollectsTheBlocksOfEveryRegionAPlanTakes()
    {
        var sequence = Sequence(
            If(1, Sequence(Code(2)), Sequence(Code(3))),
            new StructuredLoop(Owner(4), true, Sequence(Code(5)), Sequence(Code(6), new StructuredLoopContinue()), Sequence(Code(7))),
            new StructuredLoop(null, true, Sequence(Code(8), new StructuredLoopBreak()), Sequence(), Sequence()),
            new StructuredPostTestLoop(Sequence(Code(9)), Owner(10), true, Sequence(Code(11)), Sequence(Code(12))),
            new StructuredDispatcher(null,
                [new(Owner(13), null, null)],
                [new(Id(14), Sequence(Code(14), new StructuredDispatcherContinue(Id(13))))]));

        Assert.Equal("1,2,3,4,5,6,7,8,9,10,11,12,13,14", Collect(sequence));
    }

    [Theory]
    [InlineData(30, true)]
    [InlineData(31, true)]
    [InlineData(32, false)]
    public void ABranchToALabelStaysOnlyInsideWhatOpenedIt(int target, bool taken)
    {
        var region = new StructuredLabeledBlock(Id(30),
            Sequence(new StructuredLabeledLoop(Id(31), Sequence(new StructuredLabelBranch(Id(target))))));

        Assert.Equal(taken, Collect(region) is not null);
    }

    [Theory]
    [InlineData(30, 30, "1,2")]
    [InlineData(30, 40, null)]
    [InlineData(40, 30, null)]
    public void ASwitchStaysOnlyWhereItsCasesAndDefaultAreOpenLabels(int caseTarget, int defaultTarget, string? expected)
    {
        var table = new StructuredSwitch(Owner(1), [Owner(2)], [Id(caseTarget)], Id(defaultTarget));

        Assert.Equal(expected, Collect(new StructuredLabeledBlock(Id(30), Sequence(table))));
    }

    [Fact]
    public void RefusesAnyOtherRegionAndStopsThere()
    {
        var blocks = new HashSet<StructuredBlockId>();
        var region = Sequence(Code(1), Sequence(new StructuredExceptionRegion(new(0), null)), Code(2));

        Assert.False(new StructuredRegionBlockCollector().Collect(region, blocks));
        Assert.Equal("1", Show(blocks));
        Assert.Null(Collect(new StructuredExceptionRegion(new(0), null)));
    }
}
