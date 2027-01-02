// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

/// <summary>
/// Evaluation stacks by key (an instruction's offset or a block's index). Every validated method body keeps three of
/// these for the whole compile, so the table is two arrays, the keys in ascending order and their stacks, and a lookup
/// is a binary search; the stacks themselves are shared (<see cref="StackShapes"/>), since a method's instructions see
/// few distinct stacks and a program few more.
/// </summary>
[CollectionBuilder(typeof(StackDictionary), nameof(Create))]
public sealed class StackDictionary : IReadOnlyDictionary<int, ImmutableArray<CliValueKind>>
{
    private readonly int[] _keys;
    private readonly ImmutableArray<CliValueKind>[] _stacks;

    private StackDictionary(int[] keys, ImmutableArray<CliValueKind>[] stacks)
    {
        _keys = keys;
        _stacks = stacks;
    }

    public static StackDictionary Empty { get; } = new([], []);

    // A table of the given stacks; each is shared with every equal stack the compile has met.
    public static StackDictionary From(IEnumerable<KeyValuePair<int, ImmutableArray<CliValueKind>>> stacks)
    {
        ArgumentNullException.ThrowIfNull(stacks);
        if (stacks is StackDictionary table) return table;
        var pairs = new List<KeyValuePair<int, ImmutableArray<CliValueKind>>>(stacks);
        if (pairs.Count == 0) return Empty;
        pairs.Sort(static (left, right) => left.Key.CompareTo(right.Key));
        var keys = new int[pairs.Count];
        var values = new ImmutableArray<CliValueKind>[pairs.Count];
        for (var index = 0; index < pairs.Count; index++)
        {
            if (index > 0 && pairs[index].Key == pairs[index - 1].Key)
                throw new ArgumentException($"key {pairs[index].Key} appears twice", nameof(stacks));
            keys[index] = pairs[index].Key;
            values[index] = StackShapes.Share(pairs[index].Value);
        }
        return new(keys, values);
    }

    // A table of stacks that are shared already, their keys in ascending order.
    internal static StackDictionary Ordered(int[] keys, ImmutableArray<CliValueKind>[] stacks)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(stacks);
        if (keys.Length != stacks.Length) throw new ArgumentException($"{keys.Length} keys have {stacks.Length} stacks", nameof(stacks));
        for (var index = 1; index < keys.Length; index++)
        {
            if (keys[index] <= keys[index - 1]) throw new ArgumentException($"key {keys[index]} follows key {keys[index - 1]}", nameof(keys));
        }
        return keys.Length == 0 ? Empty : new(keys, stacks);
    }

    // A table of the given stacks, for a collection expression.
    public static StackDictionary Create(ReadOnlySpan<KeyValuePair<int, ImmutableArray<CliValueKind>>> stacks) =>
        stacks.IsEmpty ? Empty : From(stacks.ToArray());

    // The same stacks in a table; lets a stack map built as a dictionary stand where a table is read.
    public static implicit operator StackDictionary(ImmutableDictionary<int, ImmutableArray<CliValueKind>> stacks) =>
        From(stacks);

    public ImmutableArray<CliValueKind> this[int key] =>
        TryGetValue(key, out var stack) ? stack : throw new KeyNotFoundException($"no stack at {key}");

    public int Count => _keys.Length;

    public bool IsEmpty => _keys.Length == 0;

    public IEnumerable<int> Keys => _keys;

    public IEnumerable<ImmutableArray<CliValueKind>> Values => _stacks;

    public bool ContainsKey(int key) => IndexOf(key) >= 0;

    public bool TryGetValue(int key, [MaybeNullWhen(false)] out ImmutableArray<CliValueKind> value)
    {
        var index = IndexOf(key);
        if (index >= 0)
        {
            value = _stacks[index];
            return true;
        }
        value = default;
        return false;
    }

    // A copy with the stack at the key set, whether or not the key had one.
    public StackDictionary SetItem(int key, ImmutableArray<CliValueKind> stack)
    {
        var index = IndexOf(key);
        if (index >= 0)
        {
            var stacks = (ImmutableArray<CliValueKind>[])_stacks.Clone();
            stacks[index] = StackShapes.Share(stack);
            return new(_keys, stacks);
        }
        return Insert(~index, key, stack);
    }

    // A copy with a stack at a key that had none.
    public StackDictionary Add(int key, ImmutableArray<CliValueKind> stack)
    {
        var index = IndexOf(key);
        return index >= 0
            ? throw new ArgumentException($"key {key} already has a stack", nameof(key))
            : Insert(~index, key, stack);
    }

    // A copy without the key's stack.
    public StackDictionary Remove(int key)
    {
        var index = IndexOf(key);
        if (index < 0) return this;
        var keys = new int[_keys.Length - 1];
        var stacks = new ImmutableArray<CliValueKind>[keys.Length];
        Array.Copy(_keys, keys, index);
        Array.Copy(_keys, index + 1, keys, index, keys.Length - index);
        Array.Copy(_stacks, stacks, index);
        Array.Copy(_stacks, index + 1, stacks, index, stacks.Length - index);
        return new(keys, stacks);
    }

    // A rewritten body numbers its instructions one after another, so most keys are at their own place.
    private int IndexOf(int key) => (uint)key < (uint)_keys.Length && _keys[key] == key ? key : Array.BinarySearch(_keys, key);

    private StackDictionary Insert(int index, int key, ImmutableArray<CliValueKind> stack)
    {
        var keys = new int[_keys.Length + 1];
        var stacks = new ImmutableArray<CliValueKind>[keys.Length];
        Array.Copy(_keys, keys, index);
        Array.Copy(_keys, index, keys, index + 1, _keys.Length - index);
        Array.Copy(_stacks, stacks, index);
        Array.Copy(_stacks, index, stacks, index + 1, _stacks.Length - index);
        keys[index] = key;
        stacks[index] = StackShapes.Share(stack);
        return new(keys, stacks);
    }

    public IEnumerator<KeyValuePair<int, ImmutableArray<CliValueKind>>> GetEnumerator()
    {
        for (var index = 0; index < _keys.Length; index++) yield return new(_keys[index], _stacks[index]);
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>
/// One array for each distinct evaluation stack. Stacks are compared by their contents only, and nothing that reads them
/// compares their arrays by reference, so sharing an array between equal stacks changes no result.
/// </summary>
public static class StackShapes
{
    // The arrays met so far, each its own key; the byte is unused.
    private static readonly ConcurrentDictionary<ImmutableArray<CliValueKind>, byte> s_shapes = new(new ContentComparer());

    // The shared array with the stack's contents.
    public static ImmutableArray<CliValueKind> Share(ImmutableArray<CliValueKind> stack) => stack.IsDefault
        ? throw new ArgumentException("a stack has no contents", nameof(stack))
        : Share(stack.AsSpan());

    // The shared array with the span's contents; allocates only for a stack not met before. Threads that add the same
    // stack at once all return the one array the set kept.
    public static ImmutableArray<CliValueKind> Share(ReadOnlySpan<CliValueKind> stack)
    {
        var shapes = s_shapes.GetAlternateLookup<ReadOnlySpan<CliValueKind>>();
        if (!shapes.TryGetValue(stack, out var shared, out _))
        {
            shapes.TryAdd(stack, 0);
            shapes.TryGetValue(stack, out shared, out _);
        }
        return shared;
    }

    // The shared array with the list's contents.
    public static ImmutableArray<CliValueKind> Share(List<CliValueKind> stack) => Share(CollectionsMarshal.AsSpan(stack));

    internal sealed class ContentComparer :
        IEqualityComparer<ImmutableArray<CliValueKind>>,
        IAlternateEqualityComparer<ReadOnlySpan<CliValueKind>, ImmutableArray<CliValueKind>>
    {
        public bool Equals(ImmutableArray<CliValueKind> left, ImmutableArray<CliValueKind> right) =>
            left.AsSpan().SequenceEqual(right.AsSpan());

        public int GetHashCode(ImmutableArray<CliValueKind> stack) => Hash(stack.AsSpan());

        public bool Equals(ReadOnlySpan<CliValueKind> alternate, ImmutableArray<CliValueKind> other) =>
            alternate.SequenceEqual(other.AsSpan());

        public int GetHashCode(ReadOnlySpan<CliValueKind> alternate) => Hash(alternate);

        public ImmutableArray<CliValueKind> Create(ReadOnlySpan<CliValueKind> alternate) => [.. alternate];

        private static int Hash(ReadOnlySpan<CliValueKind> stack)
        {
            var hash = new HashCode();
            hash.AddBytes(MemoryMarshal.AsBytes(stack));
            return hash.ToHashCode();
        }
    }
}
