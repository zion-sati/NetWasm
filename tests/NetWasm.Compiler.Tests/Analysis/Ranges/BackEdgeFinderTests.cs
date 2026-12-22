// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class BackEdgeFinderTests
{
    [Fact]
    public void FindsTheEdgesThatReturnToABlockStillBeingWalked()
    {
        var graph = Graph(Body([IntType], [],
            Code(CilOperation.LoadArgument, 0), Jump(CilOperation.BranchIfTrue, 4),
            Jump(CilOperation.Branch, 5), Code(CilOperation.Nop),
            Jump(CilOperation.Branch, 5),
            Code(CilOperation.LoadArgument, 0), Jump(CilOperation.BranchIfTrue, 0),
            Code(CilOperation.Return)));
        var loopEnd = graph.Blocks.Single(block => block.StartOffset == 5).Index;

        // The two paths meet at the loop's end, which the second walk into it finds finished; a second root already
        // walked is not walked again.
        var edges = new BackEdgeFinder().Find(graph, [0, loopEnd]);

        Assert.Equal([(loopEnd, 0)], edges);
    }

    [Fact]
    public void ABlockThatBranchesToItselfIsItsOwnLoop()
    {
        var graph = Graph(Body([IntType], [],
            Code(CilOperation.LoadArgument, 0), Jump(CilOperation.BranchIfTrue, 0), Code(CilOperation.Return)));

        Assert.Equal([(0, 0)], new BackEdgeFinder().Find(graph, [0]));
    }
}
