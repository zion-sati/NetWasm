// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.TryReentries;
using static NetWasm.Compiler.Metadata.Tests.TryReentries.TryReentryFixtures;

namespace NetWasm.Compiler.Metadata.Tests.TryReentries;

public sealed class ExceptionZoneNestingBuilderTests
{
    private readonly ExceptionZoneNestingBuilder _builder = new();

    // Two catches of one try inside a finally: the try is one range, once.
    [Fact]
    public void EachRangeHasItsZonesItsParentAndTheOffsetsItIsInnermostFor()
    {
        ImmutableArray<CilInstruction> instructions = [.. Enumerable.Range(0, 6).Select(offset => At(offset, CilOperation.Nop))];

        var nesting = _builder.Build(instructions, [Catch(0, 1, 1, 1), Catch(0, 1, 2, 1), Finally(0, 4, 4, 1)]);

        Assert.NotNull(nesting);
        Assert.Equal([[Try(0, 1)], [Handler(1, 2)], [Handler(2, 3)], [Try(0, 4)], [Handler(4, 5)]], nesting.Zones);
        Assert.Equal([3, 3, 3, -1, -1], nesting.Parents);
        Assert.Equal(new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 2, [3] = 3, [4] = 4, [5] = -1 }, nesting.InnermostAt);
    }

    [Fact]
    public void ZonesThatOverlapWithoutNestingHaveNone() =>
        Assert.Null(_builder.Build([At(0, CilOperation.Nop)], [Finally(1, 2, 4, 2), Finally(2, 2, 6, 1)]));
}
