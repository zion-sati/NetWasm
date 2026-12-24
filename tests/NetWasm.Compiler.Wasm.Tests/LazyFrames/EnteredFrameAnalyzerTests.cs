// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.LazyFrames.LazyFrameFixtures;

namespace NetWasm.Compiler.Wasm.Tests.LazyFrames;

public sealed class EnteredFrameAnalyzerTests
{
    private static EnteredFrame Analyze(StructuredMethod method, int[] publishing, int[] offsets,
        ImmutableHashSet<StructuredExceptionGroupId>? eager = null, params int[] loopBlocks) =>
        new EnteredFrameAnalyzer().Analyze(
            method,
            new([.. publishing.Select(static id => new StructuredBlockId(id))], [.. offsets], []),
            eager ?? [],
            [.. loopBlocks.Select(static id => new StructuredBlockId(id))]);

    [Fact]
    public void EntersAfterAPublicationOnly()
    {
        var entered = Analyze(Branching(), [1], [1]);

        Assert.Equal([10], entered.Offsets.Order());
        Assert.Equal([1], entered.AtEnd.Select(static block => block.Value));
    }

    // The handler is a block only the unwinder reaches.
    [Theory]
    [InlineData(true, new int[] { 3, 12 })]
    [InlineData(false, new int[0])]
    public void StartsAHandlerEnteredOnlyWhenItsGroupIsEager(bool eager, int[] expected)
    {
        var branching = Branching();
        var method = branching with
        {
            Blocks = branching.Blocks.Add(new(3), Block(3, 3, [I(3, CilOperation.Nop)],
                new StructuredTerminalExit(I(12, CilOperation.Return)))),
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(new(0), Group(0, new(3))),
        };

        var entered = Analyze(method, [], [], eager ? [new(0)] : []);

        Assert.Equal(expected, entered.Offsets.Order());
    }

    [Fact]
    public void HoldsALoopsBlocksEntered()
    {
        var (method, _) = Looping();

        var entered = Analyze(method, [], [], null, 1, 2);

        Assert.Equal([1, 2, 3, 5, 10], entered.Offsets.Order());
    }
}
