// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;
using static NetWasm.Compiler.Wasm.Tests.LazyFrames.LazyFrameFixtures;

namespace NetWasm.Compiler.Wasm.Tests.LazyFrames;

public sealed class EntryLoopSelectorTests
{
    [Fact]
    public void SelectsTheLoopWhoseCyclePublishes()
    {
        var (method, loop) = Looping();

        Assert.Same(loop, Assert.Single(new EntryLoopSelector().Select(method, [2])).Region);
    }

    // Offset 3 lies after the loop, on no cycle.
    [Fact]
    public void LeavesALoopThatPublishesOnNoCycle()
    {
        var (method, _) = Looping();

        Assert.Empty(new EntryLoopSelector().Select(method, [3]));
    }
}
