// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Inlining.InliningShapes;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class CallStopsTests
{
    private static readonly CilOperand.NeverRuns Stop = new();

    [Fact]
    public void TheStopFollowsTheCallOnceItsResultIsPopped()
    {
        Assert.Same(Stop, After(I(1, CilOperation.LoadNull), I(2, CilOperation.Throw, Stop)));
        Assert.Same(Stop, After(I(1, CilOperation.Nop), I(2, CilOperation.Pop), I(3, CilOperation.LoadNull), I(4, CilOperation.Throw, Stop)));
    }

    [Fact]
    public void AnythingElseAfterTheCallIsNoStop()
    {
        Assert.Null(After(I(1, CilOperation.LoadNull), I(2, CilOperation.Throw)));
        Assert.Null(After(I(1, CilOperation.Return)));
        Assert.Null(After(I(1, CilOperation.Pop)));
    }

    private static CilOperand.NeverRuns? After(params CilInstruction[] next) =>
        CallStops.After(Body([], [I(0, CilOperation.Call), .. next]), 0);
}
