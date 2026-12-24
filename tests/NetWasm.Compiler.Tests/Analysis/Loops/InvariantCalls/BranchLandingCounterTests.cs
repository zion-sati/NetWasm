// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

public sealed class BranchLandingCounterTests
{
    private static int[] Count(params CilInstruction[] code) =>
        new BranchLandingCounter().Count(Body(code).Instructions);

    [Fact]
    public void CountsTheInstructionsBeforeEachIndexThatABranchLandsOn() =>
        Assert.Equal([0, 0, 1, 1, 1, 2, 2], Count(
            I(CilOperation.LoadInt32, 1), I(CilOperation.LoadInt32, 2), Target(CilOperation.BranchIfTrue, 1), Target(CilOperation.Branch, 1),
            I(CilOperation.Pop), Target(CilOperation.Branch, 4)));

    [Fact]
    public void WithNoBranchNothingIsLandedOn() =>
        Assert.Equal([0, 0, 0], Count(I(CilOperation.LoadInt32, 1), I(CilOperation.Pop)));

    [Fact]
    public void NoInstructionsHaveOneCount() =>
        Assert.Equal([0], new BranchLandingCounter().Count([]));
}
