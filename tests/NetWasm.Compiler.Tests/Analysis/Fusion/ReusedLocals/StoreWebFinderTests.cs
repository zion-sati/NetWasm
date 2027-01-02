// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.ReusedLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.ReusedLocals;

// A local's stores and loads one after another, S and L; an instruction's offset is ten times its index.
public sealed class StoreWebFinderTests
{
    private const int Start = ReachingStores.Entry;

    // The webs, as their stores, their loads, and whether one reads the start.
    private static string Find(string accesses, params (int Load, int[] Stores)[] reads)
    {
        ImmutableArray<CilInstruction> instructions = [.. accesses.Select(static (access, index) =>
            new CilInstruction(index * 10, index * 10 + 10, access == 'S' ? CilOperation.StoreLocal : CilOperation.LoadLocal, new CilOperand.Index(0)))];
        var body = new CilMethodBody(Analysis.Allocations.ObjectReplacement.ObjectReplacementFixtures.Body(new CilBuilder().Return()).Method, 1,
            [CliValueKind.ManagedReference], instructions);
        var webs = new StoreWebFinder().Find(instructions, new LocalUseReader().Read(body)[0], reads.ToDictionary(
            static read => read.Load * 10, static read => read.Stores.Select(static store => store == Start ? Start : store * 10).ToImmutableArray()));
        return string.Join(" | ", webs.Select(static web => $"{string.Join(' ', web.Stores)}: {string.Join(' ', web.Loads)}{(web.ReadsStart ? " start" : "")}"));
    }

    [Fact]
    public void StoresNoLoadReadsBothOfAreApart() =>
        Assert.Equal("0: 1 2 | 3: 4 | 5: ", Find("SLLSLS", (1, [0]), (2, [0]), (4, [3])));

    [Fact]
    public void ALoadJoinsWhatItMayRead() =>
        Assert.Equal("0 1: 2 | 3: 4", Find("SSLSL", (2, [0, 1]), (4, [3])));

    // The last load joins two webs that loads before it made, in either order of their stores.
    [Fact]
    public void WebsJoinThroughALoad()
    {
        Assert.Equal("0 1 2 3: 4 5 6", Find("SSSSLLL", (4, [0, 1]), (5, [2, 3]), (6, [1, 2])));
        Assert.Equal("0 1 2 3: 4 5 6 7", Find("SSSSLLLL", (4, [3, 2]), (5, [1, 0]), (6, [2, 0]), (7, [3, 1])));
    }

    [Fact]
    public void TheStartIsPartOfAWeb()
    {
        Assert.Equal("0: 1 start | 2: 3", Find("SLSL", (1, [0, Start]), (3, [2])));
        Assert.Equal("0 2: 1 3 start", Find("SLSL", (1, [Start, 0]), (3, [2, Start])));
        Assert.Equal("1: 2", Find("LSL", (0, [Start]), (2, [1])));
    }

    // One that nothing reaches, or that no store does.
    [Fact]
    public void ALoadThatReadsNothingIsInNoWeb() => Assert.Equal("0: 1", Find("SLLL", (1, [0]), (3, [])));

    // Each load joins one more store to the web before it: the steps to a web's name stay few.
    [Fact]
    public void ALongWebIsFoundInTime()
    {
        const int count = 200_000;
        var reads = Enumerable.Range(1, count - 1).Select(static index => (count + index - 1, new[] { index, index - 1 })).ToArray();

        Assert.StartsWith("0 1 2 3 ", Find(new string('S', count) + new string('L', count - 1), reads), StringComparison.Ordinal);
    }
}
