// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Generic;

namespace System
{
    public static partial class MemoryExtensions
    {
        public static bool Contains<T>(this Span<T> span, T value) => IndexOf((ReadOnlySpan<T>)span, value) >= 0;
        public static bool Contains<T>(this ReadOnlySpan<T> span, T value) => IndexOf(span, value) >= 0;

        public static int IndexOf<T>(this Span<T> span, T value) => IndexOf((ReadOnlySpan<T>)span, value);

        public static int IndexOf<T>(this ReadOnlySpan<T> span, T value)
        {
            for (int index = 0; index < span.Length; index++)
            {
                if (EqualityComparer<T>.Default.Equals(span[index], value)) return index;
            }
            return -1;
        }

        public static int LastIndexOf<T>(this Span<T> span, T value) => LastIndexOf((ReadOnlySpan<T>)span, value);

        public static int LastIndexOf<T>(this ReadOnlySpan<T> span, T value)
        {
            int index = span.Length - 1;
            while (index >= 0 && !EqualityComparer<T>.Default.Equals(span[index], value)) index--;
            return index;
        }

        public static int IndexOf<T>(this Span<T> span, ReadOnlySpan<T> value) => IndexOf((ReadOnlySpan<T>)span, value);

        public static int IndexOf<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value)
        {
            for (int index = 0; index <= span.Length - value.Length; index++)
            {
                if (span.Slice(index, value.Length).SequenceEqual(value)) return index;
            }
            return -1;
        }

        public static int LastIndexOf<T>(this Span<T> span, ReadOnlySpan<T> value) => LastIndexOf((ReadOnlySpan<T>)span, value);

        public static int LastIndexOf<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value)
        {
            for (int index = span.Length - value.Length; index >= 0; index--)
            {
                if (span.Slice(index, value.Length).SequenceEqual(value)) return index;
            }
            return -1;
        }

        public static int IndexOfAny<T>(this Span<T> span, T value0, T value1) => IndexOfAny((ReadOnlySpan<T>)span, value0, value1);

        public static int IndexOfAny<T>(this ReadOnlySpan<T> span, T value0, T value1)
        {
            for (int index = 0; index < span.Length; index++)
            {
                T element = span[index];
                if (EqualityComparer<T>.Default.Equals(element, value0) || EqualityComparer<T>.Default.Equals(element, value1)) return index;
            }
            return -1;
        }

        public static int IndexOfAny<T>(this Span<T> span, ReadOnlySpan<T> values) => IndexOfAny((ReadOnlySpan<T>)span, values);

        public static int IndexOfAny<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> values)
        {
            for (int index = 0; index < span.Length; index++)
            {
                if (values.Contains(span[index])) return index;
            }
            return -1;
        }

        // Only the white space of ASCII.
        internal static ReadOnlySpan<char> Trim(this ReadOnlySpan<char> span) => Number.SpanTrim(span);

        internal static bool ContainsAny<T>(this ReadOnlySpan<T> span, T value0, T value1, T value2) =>
            IndexOfAny(span, value0, value1) >= 0 || Contains(span, value2);

        internal static int IndexOfAnyExceptInRange(this ReadOnlySpan<char> span, char lowInclusive, char highInclusive)
        {
            for (int index = 0; index < span.Length; index++)
            {
                if ((uint)(span[index] - lowInclusive) > (uint)(highInclusive - lowInclusive)) return index;
            }
            return -1;
        }

        public static int IndexOfAnyExcept<T>(this Span<T> span, T value) => IndexOfAnyExcept((ReadOnlySpan<T>)span, value);

        public static int IndexOfAnyExcept<T>(this ReadOnlySpan<T> span, T value)
        {
            for (int index = 0; index < span.Length; index++)
            {
                if (!EqualityComparer<T>.Default.Equals(span[index], value)) return index;
            }
            return -1;
        }

        public static int Count<T>(this Span<T> span, T value) => Count((ReadOnlySpan<T>)span, value);

        public static int Count<T>(this ReadOnlySpan<T> span, T value)
        {
            int count = 0;
            foreach (T element in span)
            {
                if (EqualityComparer<T>.Default.Equals(element, value)) count++;
            }
            return count;
        }

        public static void Replace<T>(this Span<T> span, T oldValue, T newValue)
        {
            foreach (ref T element in span)
            {
                if (EqualityComparer<T>.Default.Equals(element, oldValue)) element = newValue;
            }
        }
    }
}
