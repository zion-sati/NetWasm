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

public sealed class LoopStoreCounterTests
{
    [Fact]
    public void CountsTheStoresOfTheLoopsBlocks()
    {
        var flow = Flow(SpanRead());

        var stored = new LoopStoreCounter().Count(flow.Graph, SpanLoop(flow));

        Assert.Equal((Counter, 1), Assert.Single(stored.Select(pair => (pair.Key, pair.Value))));
    }
}
