// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Numerics;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// An immutable set of a root frame's slots, one bit each: the slots a safepoint knows hold null. The root-clear
// dataflow intersects and removes slots at every safepoint of every block, for each of the four plans a method's
// emission makes; as immutable hash sets that allocated a tree node per slot, about 12 GB of the issue-253 three-app's
// O0 emission. Combining sets takes sets of one frame (one slot count).
internal sealed class RootSlotSet : IReadOnlySet<int>
{
    private readonly ulong[] _words;

    private RootSlotSet(ulong[] words)
    {
        _words = words;
        foreach (var word in words) Count += BitOperations.PopCount(word);
    }

    public int Count { get; }

    public bool IsEmpty => Count == 0;

    // No slot of a frame of the count.
    public static RootSlotSet None(int count) => new(new ulong[Words(count)]);

    // Every slot of a frame of the count.
    public static RootSlotSet All(int count)
    {
        var words = new ulong[Words(count)];
        Array.Fill(words, ulong.MaxValue);
        if (count % 64 != 0) words[^1] = (1UL << count % 64) - 1;
        return new(words);
    }

    // The slots given, each below the count.
    public static RootSlotSet Of(int count, IEnumerable<int> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);
        var words = new ulong[Words(count)];
        foreach (var slot in slots)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(slot);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, count);
            words[slot >> 6] |= 1UL << slot;
        }
        return new(words);
    }

    public RootSlotSet Intersect(RootSlotSet other) => Combine(other, static (left, right) => left & right);

    public RootSlotSet Except(RootSlotSet other) => Combine(other, static (left, right) => left & ~right);

    // The set without the slot; this set when it does not hold it.
    public RootSlotSet Remove(int slot)
    {
        if (!Contains(slot)) return this;
        var words = (ulong[])_words.Clone();
        words[slot >> 6] &= ~(1UL << slot);
        return new(words);
    }

    public bool SetEquals(RootSlotSet other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return _words.AsSpan().SequenceEqual(other._words);
    }

    public bool Contains(int item) => (uint)item < (uint)_words.Length * 64 && (_words[item >> 6] & 1UL << item) != 0;

    // The slots in ascending order.
    public IEnumerator<int> GetEnumerator()
    {
        for (var word = 0; word < _words.Length; word++)
        {
            for (var bits = _words[word]; bits != 0; bits &= bits - 1)
                yield return word * 64 + BitOperations.TrailingZeroCount(bits);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public bool IsProperSubsetOf(IEnumerable<int> other) => Set(other).IsProperSupersetOf(this);

    public bool IsProperSupersetOf(IEnumerable<int> other) => Set(other).IsProperSubsetOf(this);

    public bool IsSubsetOf(IEnumerable<int> other) => Set(other).IsSupersetOf(this);

    public bool IsSupersetOf(IEnumerable<int> other) => Set(other).IsSubsetOf(this);

    public bool Overlaps(IEnumerable<int> other) => Set(other).Overlaps(this);

    public bool SetEquals(IEnumerable<int> other) => Set(other).SetEquals(this);

    private static HashSet<int> Set(IEnumerable<int> other) =>
        [.. other ?? throw new ArgumentNullException(nameof(other))];

    private RootSlotSet Combine(RootSlotSet other, Func<ulong, ulong, ulong> combine)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other._words.Length != _words.Length)
            throw new ArgumentException("The sets are of frames with different slot counts.", nameof(other));
        var words = new ulong[_words.Length];
        for (var index = 0; index < words.Length; index++) words[index] = combine(_words[index], other._words[index]);
        return new(words);
    }

    private static int Words(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return (count + 63) >> 6;
    }
}
