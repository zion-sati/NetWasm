// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ClosedRegions;

// The loop's targets a region may end at.
public sealed class RegionTerminalFinderTests
{
    [Fact]
    public void OnlyTheInnermostLoopsTargetsAreTerminals()
    {
        var state = ControlFlowStructuringStateTestFactory.Create();
        Assert.Empty(new RegionTerminalFinder().Find(state));

        state.LoopContinueTargets.Push(1);
        state.LoopExitTargets.Push(2);
        state.LoopContinueTargets.Push(3);
        state.LoopExitTargets.Push(4);

        Assert.True(new RegionTerminalFinder().Find(state).SetEquals([3, 4]));
    }
}
