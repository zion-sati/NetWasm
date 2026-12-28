// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class DataDifferenceFinderTests
{
    // Eight equal bytes or more between two changes end a piece.
    [Theory]
    [InlineData(new int[0], new int[0])]
    [InlineData(new[] { 0 }, new[] { 100, 1 })]
    [InlineData(new[] { 3, 5 }, new[] { 103, 3 })]
    [InlineData(new[] { 3, 11 }, new[] { 103, 9 })]
    [InlineData(new[] { 3, 12 }, new[] { 103, 1, 112, 1 })]
    [InlineData(new[] { 29 }, new[] { 129, 1 })]
    public void OnlyTheBytesThatDifferAreGiven(int[] changed, int[] pieces)
    {
        var bytes = new byte[30];
        foreach (var at in changed) bytes[at] = 7;

        var found = new DataDifferenceFinder().Find(new(100, [.. bytes]), new byte[130]).ToArray();

        Assert.Equal(pieces, found.SelectMany(static piece => new[] { piece.Address, piece.Data.Length }));
        Assert.All(found, piece => Assert.Equal(bytes[(piece.Address - 100)..(piece.Address - 100 + piece.Data.Length)], piece.Data));
    }
}
