// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Generic;

namespace System
{
    public static partial class MemoryExtensions
    {
        public static void Reverse<T>(this Span<T> span)
        {
            for (int left = 0, right = span.Length - 1; left < right; left++, right--)
            {
                (span[left], span[right]) = (span[right], span[left]);
            }
        }

        public static int SequenceCompareTo<T>(this Span<T> span, ReadOnlySpan<T> other) => SequenceCompareTo((ReadOnlySpan<T>)span, other);

        public static int SequenceCompareTo<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> other)
        {
            for (int index = 0; index < span.Length && index < other.Length; index++)
            {
                int order = Comparer<T>.Default.Compare(span[index], other[index]);
                if (order != 0) return order;
            }
            return span.Length.CompareTo(other.Length);
        }

        public static void Sort<T>(this Span<T> span) =>
            ArraySortHelperForTComparer<T, DefaultOrder<T>>.IntrospectiveSort(span.Slice(DefaultOrder<T>.MoveNansToFront<byte>(span, default)), default);

        public static void Sort<T, TComparer>(this Span<T> span, TComparer comparer) where TComparer : IComparer<T> =>
            ArraySortHelperForTComparer<T, TComparer>.IntrospectiveSort(span, comparer);

        public static void Sort<TKey, TValue>(this Span<TKey> keys, Span<TValue> items)
        {
            CheckSameLength(keys, items);
            int first = DefaultOrder<TKey>.MoveNansToFront(keys, items);
            ArraySortHelperForTComparer<TKey, TValue, DefaultOrder<TKey>>.IntrospectiveSort(keys.Slice(first), items.Slice(first), default);
        }

        public static void Sort<TKey, TValue, TComparer>(this Span<TKey> keys, Span<TValue> items, TComparer comparer)
            where TComparer : IComparer<TKey>
        {
            CheckSameLength(keys, items);
            ArraySortHelperForTComparer<TKey, TValue, TComparer>.IntrospectiveSort(keys, items, comparer);
        }

        private static void CheckSameLength<TKey, TValue>(Span<TKey> keys, Span<TValue> items)
        {
            if (keys.Length != items.Length) TrapRuntime.Trap();
        }

        public static int BinarySearch<T, TComparable>(this Span<T> span, TComparable comparable)
            where TComparable : IComparable<T>, allows ref struct => BinarySearch((ReadOnlySpan<T>)span, comparable);

        public static int BinarySearch<T, TComparable>(this ReadOnlySpan<T> span, TComparable comparable)
            where TComparable : IComparable<T>, allows ref struct => SpanHelpers.BinarySearch(span, comparable);

        public static int BinarySearch<T, TComparer>(this Span<T> span, T value, TComparer comparer)
            where TComparer : IComparer<T>, allows ref struct => BinarySearch((ReadOnlySpan<T>)span, value, comparer);

        public static int BinarySearch<T, TComparer>(this ReadOnlySpan<T> span, T value, TComparer comparer)
            where TComparer : IComparer<T>, allows ref struct =>
            SpanHelpers.BinarySearch(span, new SpanHelpers.ComparerComparable<T, TComparer>(value, comparer));
    }
}
