// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.PlatformGuards;
using static NetWasm.Compiler.Metadata.Tests.PlatformGuards.PlatformImages;

namespace NetWasm.Compiler.Metadata.Tests.PlatformGuards;

public sealed class LivePredecessorFinderTests
{
    private static readonly ImmutableArray<RawCilInstruction> Raw =
        [.. Enumerable.Range(0, 6).Select(static offset => new RawCilInstruction(offset, OpCodes.Nop, null))];

    [Fact]
    public void EachWayInIsAPredecessorWithAnOutsideOneForTheEntryHandlersAndFilters()
    {
        var predecessors = new LivePredecessorFinder(new Next()).Find(Raw,
            [Region(ExceptionRegionKind.Filter, 0, 2, 4, 1, filter: 3), Region(ExceptionRegionKind.Catch, 0, 2, 5, 1)],
            ImmutableDictionary<int, int>.Empty, [0, 1]);

        Assert.Equal([-1], predecessors[0].ToArray());
        Assert.Equal([0], predecessors[1].ToArray());
        Assert.Equal([1], predecessors[2].ToArray());
        Assert.Equal([-1], predecessors[3].ToArray());
        Assert.Equal([-1], predecessors[4].ToArray());
        Assert.Equal([-1], predecessors[5].ToArray());
    }

    [Fact]
    public void TheResolverIsRequired() =>
        Assert.Throws<ArgumentNullException>("successors", () => new LivePredecessorFinder(null!));

    private sealed class Next : IGuardedSuccessorResolver
    {
        public ImmutableArray<int> Resolve(ImmutableArray<RawCilInstruction> raw, int index,
            IReadOnlyDictionary<int, int> branches) => [raw[index].Offset + 1];
    }
}
