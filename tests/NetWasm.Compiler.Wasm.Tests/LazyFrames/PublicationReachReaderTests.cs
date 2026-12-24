// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.LazyFrames;
using static NetWasm.Compiler.Wasm.Tests.LazyFrames.LazyFrameFixtures;

namespace NetWasm.Compiler.Wasm.Tests.LazyFrames;

public sealed class PublicationReachReaderTests
{
    // Blocks 0 -> 1 or 2, with a group over blocks 0 to 2 whose handler is block 2: a publication reached from the
    // handler is reached from every protected block.
    [Fact]
    public void ReadsThePredecessorsAndTheProtectedBlocksOfAHandlerThatReaches()
    {
        var method = Branching() with
        {
            ExceptionGroups = ImmutableDictionary<StructuredExceptionGroupId, StructuredExceptionGroup>.Empty
                .Add(new(0), Group(0, new(2))),
        };
        var predecessors = StructuredBlockEdges.Predecessors(method);

        var reaching = new PublicationReachReader().Read(method, predecessors, [new(2)]);

        Assert.Equal([0, 1, 2], reaching.Select(static block => block.Value).Order());
    }

    [Fact]
    public void ReachesOnlyThePredecessorsWithoutAHandler()
    {
        var method = Branching();

        var reaching = new PublicationReachReader().Read(method, StructuredBlockEdges.Predecessors(method), [new(1)]);

        Assert.Equal([0, 1], reaching.Select(static block => block.Value).Order());
    }
}
