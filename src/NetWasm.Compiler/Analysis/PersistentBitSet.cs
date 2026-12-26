// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Numerics;

namespace NetWasm.Compiler.Analysis;

// A set of the numbers below a capacity fixed when it is made, kept persistent: 64 numbers to a leaf word under nodes
// of 32, a change copies the path to its leaf and shares every other subtree, and a subtree that holds no number is
// absent. A forward analysis then copies a block's state for nothing, and meeting two states costs only the subtrees
// they do not share. A range of numbers is a run of leaves, so removing a range or asking whether it holds any number
// visits only the subtrees that hold some, besides the two paths to the range's ends.
internal sealed class PersistentBitSet
{
    private const int LeafBits = 6;
    private const int NodeBits = 5;
    private const int Width = 1 << NodeBits;

    private readonly int _levels;
    private readonly object? _root;

    private PersistentBitSet(int levels, object? root)
    {
        _levels = levels;
        _root = root;
    }

    // No number, of a set that holds numbers below the capacity.
    internal static PersistentBitSet Empty(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        var levels = 0;
        for (var span = 1L << LeafBits; span < capacity; span <<= NodeBits)
        {
            levels++;
        }
        return new(levels, null);
    }

    internal bool Contains(int number)
    {
        var node = _root;
        for (var level = _levels; level > 0 && node is not null; level--)
        {
            node = ((object?[])node)[Child(number, level)];
        }
        return node is Leaf leaf && (leaf.Bits & Bit(number)) != 0;
    }

    // This set with the number; this set itself where it holds the number already.
    internal PersistentBitSet With(int number) => Rooted(Write(_root, _levels, number, true));

    // This set without the number; this set itself where it does not hold it.
    internal PersistentBitSet Without(int number) => Rooted(Write(_root, _levels, number, false));

    // The numbers both sets hold; this set itself where the other holds every number this one does, so whether a
    // meet changed a state is a reference comparison. Both sets are of one capacity.
    internal PersistentBitSet Intersect(PersistentBitSet other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Rooted(Intersect(_root, other._root, _levels));
    }

    // Whether the set holds a number from start up to, but not including, end.
    internal bool Any(int start, int end) => start < end && Any(_root, _levels, 0, start, end);

    // This set without the numbers from start up to, but not including, end, each of which it held added to removed;
    // this set itself where it held none of them. It keeps the ones spared holds, a set of the same capacity.
    internal PersistentBitSet Without(int start, int end, List<int> removed, PersistentBitSet? spared = null)
    {
        ArgumentNullException.ThrowIfNull(removed);
        return Rooted(Remove(_root, spared?._root, _levels, 0, start, end, removed));
    }

    private PersistentBitSet Rooted(object? root) => ReferenceEquals(root, _root) ? this : new(_levels, root);

    private static int Child(int number, int level) => (number >> (LeafBits + NodeBits * (level - 1))) & (Width - 1);

    private static ulong Bit(int number) => 1UL << (number & ((1 << LeafBits) - 1));

    // The count of numbers a subtree at the level covers.
    private static long Span(int level) => 1L << (LeafBits + NodeBits * level);

    private static object? Write(object? node, int level, int number, bool present)
    {
        if (level == 0)
        {
            var bits = (node as Leaf)?.Bits ?? 0;
            var written = present ? bits | Bit(number) : bits & ~Bit(number);
            return written == bits ? node : written == 0 ? null : new Leaf(written);
        }
        var children = (object?[]?)node;
        var index = Child(number, level);
        var child = children?[index];
        var updated = Write(child, level - 1, number, present);
        return ReferenceEquals(updated, child) ? node : Replaced(children, index, updated);
    }

    private static object? Intersect(object? left, object? right, int level)
    {
        if (ReferenceEquals(left, right) || left is null)
        {
            return left;
        }
        if (right is null)
        {
            return null;
        }
        if (level == 0)
        {
            var (leftBits, met) = (((Leaf)left).Bits, ((Leaf)left).Bits & ((Leaf)right).Bits);
            return met == leftBits ? left : met == 0 ? null : new Leaf(met);
        }
        var (leftChildren, rightChildren) = ((object?[])left, (object?[])right);
        object?[]? children = null;
        for (var index = 0; index < Width; index++)
        {
            var child = Intersect(leftChildren[index], rightChildren[index], level - 1);
            if (!ReferenceEquals(child, leftChildren[index]))
            {
                (children ??= (object?[])leftChildren.Clone())[index] = child;
            }
        }
        return children is null ? left : Collapsed(children);
    }

    // A present subtree holds a number, so one the range covers whole holds one of the range's.
    private static bool Any(object? node, int level, long first, int start, int end)
    {
        if (node is null)
        {
            return false;
        }
        var span = Span(level);
        if (start <= first && first + span <= end)
        {
            return true;
        }
        if (level == 0)
        {
            return (((Leaf)node).Bits & Mask(first, start, end)) != 0;
        }
        var children = (object?[])node;
        var childSpan = Span(level - 1);
        for (var index = FirstChild(first, childSpan, start); index < Width && first + index * childSpan < end; index++)
        {
            if (Any(children[index], level - 1, first + index * childSpan, start, end))
            {
                return true;
            }
        }
        return false;
    }

    private static object? Remove(object? node, object? spared, int level, long first, int start, int end, List<int> removed)
    {
        if (node is null)
        {
            return null;
        }
        if (level == 0)
        {
            var bits = ((Leaf)node).Bits;
            var hit = bits & Mask(first, start, end) & ~(((Leaf?)spared)?.Bits ?? 0);
            if (hit == 0)
            {
                return node;
            }
            for (var rest = hit; rest != 0; rest &= rest - 1)
            {
                removed.Add((int)(first + BitOperations.TrailingZeroCount(rest)));
            }
            return bits == hit ? null : new Leaf(bits & ~hit);
        }
        var children = (object?[])node;
        var childSpan = Span(level - 1);
        object?[]? copy = null;
        for (var index = FirstChild(first, childSpan, start); index < Width && first + index * childSpan < end; index++)
        {
            var child = Remove(children[index], ((object?[]?)spared)?[index], level - 1, first + index * childSpan, start, end, removed);
            if (!ReferenceEquals(child, children[index]))
            {
                (copy ??= (object?[])children.Clone())[index] = child;
            }
        }
        return copy is null ? node : Collapsed(copy);
    }

    // The first child of a node starting at first whose numbers reach start.
    private static int FirstChild(long first, long childSpan, int start) => start <= first ? 0 : (int)((start - first) / childSpan);

    // The bits of the leaf starting at first that the range covers.
    private static ulong Mask(long first, int start, int end)
    {
        var low = (int)Math.Max(0, start - first);
        var high = (int)Math.Min(1L << LeafBits, end - first);
        var below = high == 1 << LeafBits ? ulong.MaxValue : (1UL << high) - 1;
        return below & ~((1UL << low) - 1);
    }

    private static object?[]? Replaced(object?[]? children, int index, object? child)
    {
        var copy = children is null ? new object?[Width] : (object?[])children.Clone();
        copy[index] = child;
        return Collapsed(copy);
    }

    private static object?[]? Collapsed(object?[] children)
    {
        foreach (var child in children)
        {
            if (child is not null)
            {
                return children;
            }
        }
        return null;
    }

    private sealed class Leaf(ulong bits)
    {
        internal ulong Bits { get; } = bits;
    }
}
