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

public sealed class LoopEntryBranchFinderTests
{
    [Fact]
    public void FindsTheUnconditionalBranchIntoTheGuard()
    {
        var flow = Flow(SpanRead());

        var entries = new LoopEntryBranchFinder().Find(flow.Graph, SpanLoop(flow));

        Assert.Equal(2, Assert.Single(entries!.Value));
    }

    // A guard also entered by a conditional branch is not replaced by a test.
    [Fact]
    public void FindsNoEntriesWhereTheGuardIsEnteredOtherwise()
    {
        var flow = Flow(SpanRead());
        var loop = Induction(flow, Body, Increment, Increment, Increment);

        Assert.Null(new LoopEntryBranchFinder().Find(flow.Graph, loop));
    }
}
