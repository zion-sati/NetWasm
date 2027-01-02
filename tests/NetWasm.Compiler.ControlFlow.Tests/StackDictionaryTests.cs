// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests;

// Evaluation stacks by offset or block: two sorted arrays read as the map they stand for, with equal stacks shared.
public sealed class StackDictionaryTests
{
    private static readonly StackDictionary Stacks = StackDictionary.From(
        new Dictionary<int, ImmutableArray<CliValueKind>> { [7] = [CliValueKind.I4], [2] = [], [5] = [CliValueKind.I4] });

    [Fact]
    public void ItReadsAsAMapInKeyOrder()
    {
        Assert.Equal([CliValueKind.I4], Stacks[7]);
        Assert.Empty(Stacks[2]);
        Assert.Throws<KeyNotFoundException>(() => Stacks[3]);
        Assert.True(Stacks.ContainsKey(5));
        Assert.False(Stacks.ContainsKey(6));
        Assert.False(Stacks.TryGetValue(8, out _));
        Assert.Equal([2, 5, 7], Stacks.Keys);
        Assert.Equal(3, Stacks.Values.Count());
        Assert.Equal([2, 5, 7], Stacks.Select(pair => pair.Key));
        Assert.Equal(3, ((IEnumerable)Stacks).Cast<object>().Count());
        Assert.Equal(3, Stacks.Count);
        Assert.False(Stacks.IsEmpty);
        Assert.True(StackDictionary.Empty.IsEmpty);
    }

    [Fact]
    public void EqualStacksShareOneArray()
    {
        Assert.True(Stacks[5] == Stacks[7]);
        ImmutableArray<CliValueKind> fresh = [CliValueKind.F8, CliValueKind.ManagedReference];
        var shared = StackShapes.Share(fresh);
        Assert.True(shared == StackShapes.Share(ImmutableArray.Create(CliValueKind.F8, CliValueKind.ManagedReference)));
        Assert.True(shared == StackShapes.Share(new List<CliValueKind> { CliValueKind.F8, CliValueKind.ManagedReference }));
        ReadOnlySpan<CliValueKind> span = [CliValueKind.V128, CliValueKind.I8, CliValueKind.F4];
        Assert.True(StackShapes.Share(new List<CliValueKind> { CliValueKind.V128, CliValueKind.I8, CliValueKind.F4 }) ==
            StackShapes.Share(span));
        Assert.True(StackShapes.Share(new List<CliValueKind>()).IsEmpty);
        Assert.True(StackShapes.Share(ImmutableArray<CliValueKind>.Empty).IsEmpty);
        Assert.Throws<ArgumentException>(() => StackShapes.Share(default(ImmutableArray<CliValueKind>)));

        var comparer = new StackShapes.ContentComparer();
        Assert.True(comparer.Equals(fresh, ImmutableArray.Create(CliValueKind.F8, CliValueKind.ManagedReference)));
        Assert.False(comparer.Equals(fresh, [CliValueKind.F8]));
        Assert.Equal(comparer.GetHashCode(fresh), comparer.GetHashCode(fresh.AsSpan()));
    }

    [Fact]
    public void CopiesSetAddAndRemoveOneKey()
    {
        var set = Stacks.SetItem(5, [CliValueKind.I8]).SetItem(9, [CliValueKind.F4]).SetItem(0, []);
        Assert.Equal([CliValueKind.I8], set[5]);
        Assert.Equal([0, 2, 5, 7, 9], set.Keys);
        Assert.Equal([CliValueKind.I4], Stacks[5]);

        var added = Stacks.Add(6, [CliValueKind.NativeInt]);
        Assert.Equal([2, 5, 6, 7], added.Keys);
        Assert.Throws<ArgumentException>(() => added.Add(6, []));

        Assert.Equal([2, 7], Stacks.Remove(5).Keys);
        Assert.Equal([5, 7], Stacks.Remove(2).Keys);
        Assert.Equal([2, 5], Stacks.Remove(7).Keys);
        Assert.Same(Stacks, Stacks.Remove(4));
    }

    [Fact]
    public void ItIsMadeFromAnyMapOnceAndRejectsARepeatedKey()
    {
        Assert.Same(Stacks, StackDictionary.From(Stacks));
        Assert.Same(StackDictionary.Empty, StackDictionary.From([]));
        Assert.Throws<ArgumentNullException>(() => StackDictionary.From(null!));
        Assert.Throws<ArgumentException>(() => StackDictionary.From(
            [new(1, []), new(1, [CliValueKind.I4])]));

        StackDictionary converted = ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty.Add(3, [CliValueKind.I4]);
        Assert.Equal([3], converted.Keys);

        StackDictionary empty = [];
        StackDictionary one = [new(4, [CliValueKind.F8])];
        Assert.Same(StackDictionary.Empty, empty);
        Assert.Equal([CliValueKind.F8], one[4]);
    }

    // A key can be at its own place, before it or after it.
    [Fact]
    public void AKeyIsFoundWhereverItIs()
    {
        var table = StackDictionary.From([new(0, []), new(1, [CliValueKind.I4]), new(3, [CliValueKind.F8]), new(4, [CliValueKind.I8])]);

        Assert.Empty(table[0]);
        Assert.Equal([CliValueKind.I4], table[1]);
        Assert.Equal([CliValueKind.F8], table[3]);
        Assert.Equal([CliValueKind.I8], table[4]);
        Assert.False(table.ContainsKey(2));
        Assert.False(table.ContainsKey(5));
        Assert.False(table.ContainsKey(-1));
    }

    [Fact]
    public void AnOrderedTableTakesItsKeysAsTheyAre()
    {
        var table = StackDictionary.Ordered([2, 6], [[], [CliValueKind.F4]]);

        Assert.Equal([2, 6], table.Keys);
        Assert.Equal([CliValueKind.F4], table[6]);
        Assert.Same(StackDictionary.Empty, StackDictionary.Ordered([], []));
        Assert.Throws<ArgumentException>(() => StackDictionary.Ordered([2, 2], [[], []]));
        Assert.Throws<ArgumentException>(() => StackDictionary.Ordered([3, 2], [[], []]));
        Assert.Throws<ArgumentException>(() => StackDictionary.Ordered([1], []));
        Assert.Throws<ArgumentNullException>(() => StackDictionary.Ordered(null!, []));
        Assert.Throws<ArgumentNullException>(() => StackDictionary.Ordered([], null!));
    }
}
