// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups.ExceptionGroupFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.ExceptionGroups;

// The groups of a method's regions.
public sealed class ExceptionGroupSourceReaderTests
{
    private readonly ExceptionGroupSourceReader _reader = new();

    [Fact]
    public void RegionsOfOneTryAreOneGroupInTheOrderTheyCome()
    {
        var (first, other, second, shorter) = (Finally(4, 2), Finally(0, 2), Finally(4, 2, 7), Finally(4, 1));

        var groups = _reader.Read(State().Graph, [first, other, second, shorter]);

        Assert.Equal([(4, 2), (0, 2), (4, 1)], groups.Select(group => (group.TryOffset, group.TryLength)));
        Assert.Equal([first, second], groups[0].Regions);
    }

    [Fact]
    public void ATryWithNoReachableBlockIsNoGroup()
    {
        var graph = State(unreachable: [2, 3, 8, 9]).Graph;

        var groups = _reader.Read(graph, [Finally(2, 2, 5), Finally(2, 3, 5), Finally(1, 2, 5), Finally(8, 1), Finally(6, 1)]);

        Assert.Equal([(2, 3), (1, 2), (6, 1)], groups.Select(group => (group.TryOffset, group.TryLength)));
    }
}
