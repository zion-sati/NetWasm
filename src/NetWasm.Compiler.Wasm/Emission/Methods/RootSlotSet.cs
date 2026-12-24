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
    public static RootSlotSet All(int count) => new(AllWords(count));

    // Every slot of a frame of the count, to take slots out of before it is made a set: a safepoint's inactive slots,
    // every slot but its live ones, are made with one array rather than a set of the live slots and two differences.
    public static Builder AllBut(int count) => new(count, AllWords(count));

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

    // The result is often one of the two sets (the meet of equal facts, a difference that takes out no slot this set
    // holds), and that set is the answer then, without a copy.
    private RootSlotSet Combine(RootSlotSet other, Func<ulong, ulong, ulong> combine)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other._words.Length != _words.Length)
            throw new ArgumentException("The sets are of frames with different slot counts.", nameof(other));
        var isThis = true;
        var isOther = true;
        for (var index = 0; index < _words.Length; index++)
        {
            var word = combine(_words[index], other._words[index]);
            isThis &= word == _words[index];
            isOther &= word == other._words[index];
        }
        if (isThis) return this;
        if (isOther) return other;
        var words = new ulong[_words.Length];
        for (var index = 0; index < words.Length; index++) words[index] = combine(_words[index], other._words[index]);
        return new(words);
    }

    private static ulong[] AllWords(int count)
    {
        var words = new ulong[Words(count)];
        Array.Fill(words, ulong.MaxValue);
        if (count % 64 != 0) words[^1] = (1UL << count % 64) - 1;
        return words;
    }

    private static int Words(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        return (count + 63) >> 6;
    }

    // A set being made: slots are taken out of it, each below the frame's count, and then it is made a set, once. A
    // class, so no copy of it can change the set after it is made.
    internal sealed class Builder(int count, ulong[] words)
    {
        private ulong[]? _words = words;

        internal void Remove(int slot)
        {
            var words = _words ?? throw new InvalidOperationException("The set is already made.");
            ArgumentOutOfRangeException.ThrowIfNegative(slot);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(slot, count);
            words[slot >> 6] &= ~(1UL << slot);
        }

        internal RootSlotSet ToSet()
        {
            var words = _words ?? throw new InvalidOperationException("The set is already made.");
            _words = null;
            return new(words);
        }
    }
}
