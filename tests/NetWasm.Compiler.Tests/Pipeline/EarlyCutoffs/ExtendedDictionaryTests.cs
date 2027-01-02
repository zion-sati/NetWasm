// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Collections.Immutable;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ExtendedDictionaryTests
{
    private static readonly Dictionary<string, int> Entries = new() { ["a"] = 1, ["b"] = 2 };
    private static readonly ExtendedDictionary<string, int> Extended =
        new(Entries, ImmutableDictionary<string, int>.Empty.Add("b", 3).Add("c", 4));

    [Fact]
    public void AnAddedEntryIsThereAndTakesThePlaceOfItsKeysOwn()
    {
        Assert.Equal((1, 3, 4), (Extended["a"], Extended["b"], Extended["c"]));
        Assert.Throws<KeyNotFoundException>(() => Extended["d"]);
        Assert.Equal((true, true, false), (Extended.ContainsKey("a"), Extended.ContainsKey("c"), Extended.ContainsKey("d")));
        Assert.True(Extended.TryGetValue("a", out var own) && Extended.TryGetValue("b", out var replaced) && (own, replaced) == (1, 3));
        Assert.False(Extended.TryGetValue("d", out _));
    }

    [Fact]
    public void ListsEachKeyOnce()
    {
        Assert.Equal(3, Extended.Count);
        Assert.Equal(["a", "b", "c"], Extended.Keys.Order());
        Assert.Equal([1, 3, 4], Extended.Values.Order());
        var entries = ((IEnumerable)Extended).GetEnumerator();
        Assert.True(entries.MoveNext() && entries.MoveNext() && entries.MoveNext());
        Assert.False(entries.MoveNext());
    }

    [Fact]
    public void NeedsBoth()
    {
        Assert.Throws<ArgumentNullException>("entries", () => new ExtendedDictionary<string, int>(null!, ImmutableDictionary<string, int>.Empty));
        Assert.Throws<ArgumentNullException>("added", () => new ExtendedDictionary<string, int>(Entries, null!));
    }
}
