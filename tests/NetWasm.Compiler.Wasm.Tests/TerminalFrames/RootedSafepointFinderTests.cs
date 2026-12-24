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

public sealed class RootedSafepointFinderTests
{
    private static readonly RootSource Argument = new(RootSourceKind.Argument, 0);

    private static readonly StructuredMethod Run = Method(Sequence(),
        Block(1, Condition(19), I(10, CilOperation.Nop)),
        Block(2, Return(29), I(20, CilOperation.Nop)),
        Block(3, Flow(1), I(30, CilOperation.Nop)));

    private static RootedSafepoints? Find(params SafepointRootMap[] points) =>
        new RootedSafepointFinder().Find(Run, Roots(1, points), Set(1, 2, 3));

    [Fact]
    public void GivesTheBlocksOfTheSafepointsThatHoldRoots()
    {
        var rooted = Find(Point(19, Argument), new(29, [], [Argument]), Point(30))!;

        Assert.Equal([19, 29], rooted.Points.Select(point => point.IlOffset).Order());
        Assert.Equal("1,2", Show(rooted.Blocks));
        Assert.Equal(1, rooted.BlockOf[10].Value);
        Assert.Equal(2, rooted.BlockOf[20].Value);
        Assert.Equal(3, rooted.BlockOf[30].Value);
    }

    [Theory]
    [InlineData(50)]
    [InlineData(900)]
    public void ARootedSafepointNoBlockHoldsKeepsTheFrame(int offset) => Assert.Null(Find(Point(offset, Argument)));
}
