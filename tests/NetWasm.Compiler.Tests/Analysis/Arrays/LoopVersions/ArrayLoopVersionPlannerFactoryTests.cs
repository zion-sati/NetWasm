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

public sealed class ArrayLoopVersionPlannerFactoryTests
{
    [Fact]
    public void ComposesAPlannerThatProvesASpanReadsCheck()
    {
        var flow = Flow(SpanRead());

        var version = Assert.Single(ArrayLoopVersionPlannerFactory.Create(new FakeInduction(SpanLoop(flow))).Plan(flow));

        Assert.Equal((Start, Length), Assert.Single(version.Ranges));
        Assert.Equal(Check, Assert.Single(version.Checks));
        Assert.Equal(2, Assert.Single(version.Entries));
    }

    private sealed class FakeInduction(ArrayLoopInduction loop) : IArrayLoopInductionAnalyzer
    {
        public ImmutableArray<ArrayLoopInduction> Analyze(ValidatedControlFlowGraph controlFlow) => [loop];
    }
}
