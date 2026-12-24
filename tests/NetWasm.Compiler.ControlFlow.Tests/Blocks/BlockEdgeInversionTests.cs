// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Blocks;
using Xunit;

namespace NetWasm.Compiler.ControlFlow.Tests.Blocks;

public sealed class BlockEdgeInversionTests
{
    [Fact]
    public void EachBlockKnowsItsSourcesInOrder()
    {
        ImmutableArray<int>[] successors = [[2, 1], [2], []];

        var predecessors = BlockEdgeInversion.Invert(successors);

        Assert.Equal(["", "0", "0 1"], predecessors.Select(sources => string.Join(" ", sources)));
    }
}
