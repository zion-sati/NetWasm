// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.LazyFrames.LazyFrameFixtures;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class StructuredBlockEdgesTests
{
    [Fact]
    public void ReadsABlocksOffsetsItsExitsAmongThem() => Assert.Equal([4, 5, 9], StructuredBlockEdges.Offsets(
        Block(0, 4, [I(4, CilOperation.Nop), I(5, CilOperation.Nop)], new StructuredTerminalExit(I(9, CilOperation.Return)))));

    [Fact]
    public void ReadsOnlyTheInstructionsOffsetsWhenTheExitIsNoInstruction() => Assert.Equal([4], StructuredBlockEdges.Offsets(
        Block(0, 4, [I(4, CilOperation.Nop)], new StructuredFallthroughExit(new(1)))));

    [Fact]
    public void ReadsEachBlocksPredecessorsAndEachGroupsHandlerEntries()
    {
        var method = Branching() with
        {
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(new(0), Group(0, new(2))),
        };

        var predecessors = StructuredBlockEdges.Predecessors(method);

        Assert.Empty(predecessors[new(0)]);
        Assert.Equal([0], predecessors[new(1)].Select(static block => block.Value));
        Assert.Equal([0], predecessors[new(2)].Select(static block => block.Value));
        Assert.Equal([2], Assert.Single(StructuredBlockEdges.HandlerEntries(method)).Value.Select(static block => block.Value));
    }
}
