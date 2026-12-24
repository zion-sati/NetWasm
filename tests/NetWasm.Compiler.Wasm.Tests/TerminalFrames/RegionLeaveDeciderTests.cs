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

public sealed class RegionLeaveDeciderTests
{
    private static readonly StructuredMethod Run = Method(Sequence(),
        Block(1, Return()), Block(2, Throw()), Block(3, Flow(1)), Block(4, new StructuredTerminalExit(I(40, CilOperation.EndFinally))));

    private static bool Leaves(StructuredRegion region) => new RegionLeaveDecider().Decide(Run, region);

    [Fact]
    public void ABlockLeavesWhereItReturnsOrThrows()
    {
        Assert.True(Leaves(Code(1)));
        Assert.True(Leaves(Code(2)));
        Assert.False(Leaves(Code(3)));
        Assert.False(Leaves(Code(4)));
    }

    [Fact]
    public void ASequenceLeavesWhereItsLastRegionDoesAndAnIfWhereBothArmsDo()
    {
        Assert.True(Leaves(Sequence(Code(3), Code(1))));
        Assert.False(Leaves(Sequence(Code(1), Code(3))));
        Assert.False(Leaves(Sequence()));
        Assert.True(Leaves(If(3, Sequence(Code(1)), Sequence(Code(2)))));
        Assert.False(Leaves(If(3, Sequence(Code(1)), Sequence(Code(3)))));
        Assert.False(Leaves(If(3, Sequence(Code(3)), Sequence(Code(2)))));
        Assert.False(Leaves(new StructuredLoopBreak()));
    }
}
