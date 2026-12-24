// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.Tests;

// A program's dictionaries and sets read what they were made of, in the order it was added, and a copy taken to change
// some entries leaves them as they were.
public sealed class ProgramCollectionsTests
{
    [Fact]
    public void ADictionaryReadsTheEntriesItAdoptedInTheOrderTheyWereAdded()
    {
        var entries = new Dictionary<string, int>(StringComparer.Ordinal) { ["c"] = 3, ["a"] = 1, ["b"] = 2 };
        var dictionary = ProgramCollections.Adopt(entries);

        Assert.Equal(3, dictionary.Count);
        Assert.Same(StringComparer.Ordinal, dictionary.Comparer);
        Assert.Equal(2, dictionary["b"]);
        Assert.True(dictionary.ContainsKey("a"));
        Assert.False(dictionary.ContainsKey("d"));
        Assert.True(dictionary.TryGetValue("c", out var c));
        Assert.Equal(3, c);
        Assert.False(dictionary.TryGetValue("d", out _));
        Assert.Equal(["c", "a", "b"], dictionary.Keys);
        Assert.Equal([3, 1, 2], dictionary.Values);
        Assert.Equal(["c", "a", "b"], dictionary.Select(entry => entry.Key));
    }

    [Fact]
    public void ADictionaryAnswersAsAReadOnlyDictionary()
    {
        IReadOnlyDictionary<string, int> dictionary =
            ProgramCollections.DictionaryOf([new KeyValuePair<string, int>("x", 1), new("y", 2)]);

        Assert.Equal(["x", "y"], dictionary.Keys);
        Assert.Equal([1, 2], dictionary.Values);
        Assert.Equal(["x", "y"], ((IEnumerable<KeyValuePair<string, int>>)dictionary).Select(entry => entry.Key));
        Assert.Equal(2, ((System.Collections.IEnumerable)dictionary).Cast<object>().Count());
    }

    [Fact]
    public void ACopyOfADictionaryChangesWithoutIt()
    {
        var dictionary = new[] { new KeyValuePair<string, int>("a", 1) }.ToProgramDictionary(StringComparer.OrdinalIgnoreCase);

        var copy = dictionary.ToDictionary();
        copy["A"] = 2;
        copy.Add("b", 3);

        Assert.Same(StringComparer.OrdinalIgnoreCase, copy.Comparer);
        Assert.Equal(2, copy.Count);
        Assert.Equal(1, dictionary["a"]);
        Assert.Single(dictionary);
    }

    [Fact]
    public void TheEmptyDictionaryAndSetHoldNothing()
    {
        Assert.Empty(ProgramCollections.EmptyDictionary<string, int>());
        Assert.Same(ProgramCollections.EmptyDictionary<string, int>(), ProgramCollections.EmptyDictionary<string, int>());
        Assert.Empty(ProgramCollections.EmptySet<int>());
        Assert.Same(ProgramCollections.EmptySet<int>(), ProgramCollections.EmptySet<int>());
    }

    [Fact]
    public void ASetReadsTheItemsItAdoptedInTheOrderTheyWereAdded()
    {
        var set = ProgramCollections.Adopt(new HashSet<string>(StringComparer.Ordinal) { "c", "a", "b" });

        Assert.Equal(3, set.Count);
        Assert.Same(StringComparer.Ordinal, set.Comparer);
        Assert.True(set.Contains("a"));
        Assert.False(set.Contains("d"));
        Assert.Equal(["c", "a", "b"], set);
        Assert.Equal(["c", "a", "b"], ((IEnumerable<string>)set).ToArray());
        Assert.Equal(3, ((System.Collections.IEnumerable)set).Cast<object>().Count());
    }

    [Fact]
    public void ASetComparesWithOtherSetsAsItsItemsDo()
    {
        ProgramSet<int> set = [1, 2];

        Assert.True(set.IsSubsetOf([1, 2, 3]));
        Assert.True(set.IsProperSubsetOf([1, 2, 3]));
        Assert.True(set.IsSupersetOf([1]));
        Assert.True(set.IsProperSupersetOf([2]));
        Assert.True(set.Overlaps([2, 5]));
        Assert.False(set.Overlaps([5]));
        Assert.True(set.SetEquals([2, 1]));
    }

    [Fact]
    public void ACopyOfASetChangesWithoutIt()
    {
        List<string> items = ["a"];
        var set = items.ToProgramSet(StringComparer.OrdinalIgnoreCase);

        var copy = set.ToHashSet();
        copy.Add("b");

        Assert.Same(StringComparer.OrdinalIgnoreCase, copy.Comparer);
        Assert.True(copy.TryGetValue("A", out var a));
        Assert.Equal("a", a);
        Assert.Single(set);
        Assert.Equal(["x"], ProgramCollections.SetOf(["x", "x"]));
    }

    [Fact]
    public void NothingIsAdoptedOrCopiedFromNull()
    {
        Assert.Throws<ArgumentNullException>(() => ProgramCollections.Adopt((Dictionary<string, int>)null!));
        Assert.Throws<ArgumentNullException>(() => ProgramCollections.Adopt((HashSet<string>)null!));
        Assert.Throws<ArgumentNullException>(() => ProgramCollections.DictionaryOf<string, int>(null!));
        Assert.Throws<ArgumentNullException>(() => ProgramCollections.SetOf<string>((IEnumerable<string>)null!));
    }
}
