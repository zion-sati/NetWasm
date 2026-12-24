// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.LoopVersions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions.LoopVersionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions;

public sealed class IndexLivenessCheckerTests
{
    private static bool Live(Action<CilBuilder> exit)
    {
        var flow = Flow(SpanRead(exit));
        return new IndexLivenessChecker().Check(flow.Graph, SpanLoop(flow));
    }

    [Fact]
    public void FindsAnIndexNoPathFromTheLoopReads() =>
        Assert.False(Live(code => code.Local(CilOperation.LoadLocal, Start).Return()));

    [Fact]
    public void FindsAnIndexAPathReads() => Assert.True(Live(code => code.Local(CilOperation.LoadLocal, Counter).Return()));

    [Fact]
    public void FindsAnIndexWrittenBeforeItIsRead() => Assert.False(Live(code => code
        .Op(CilOperation.LoadInt32, 0).Local(CilOperation.StoreLocal, Counter)
        .Local(CilOperation.LoadLocal, Counter).Return()));

    // Both arms of the branch reach the same block, which is followed once.
    [Theory]
    [InlineData(Start, false)]
    [InlineData(Counter, true)]
    public void FollowsThePathsOnwards(int local, bool live) => Assert.Equal(live, Live(code => code
        .Local(CilOperation.LoadLocal, Start).Branch(CilOperation.BranchIfTrue, "other")
        .Branch(CilOperation.Branch, "join")
        .Label("other").Branch(CilOperation.Branch, "join")
        .Label("join").Branch(CilOperation.Branch, "read")
        .Label("read").Local(CilOperation.LoadLocal, local).Return()));
}
