// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Generic;

namespace System
{
    // The methods of spans that are not their own. They compare elements as EqualityComparer<T>.Default and Comparer<T>.Default do.
    public static partial class MemoryExtensions
    {
        public static Span<T> AsSpan<T>(this T[] array) => new Span<T>(array);
        public static Span<T> AsSpan<T>(this T[] array, int start) => new Span<T>(array).Slice(start);
        public static Span<T> AsSpan<T>(this T[] array, int start, int length) => new Span<T>(array, start, length);
        public static Span<T> AsSpan<T>(this T[] array, Range range) => new Span<T>(array)[range];

        // C# calls it to convert a string, so it converts none itself.
        public static unsafe ReadOnlySpan<char> AsSpan(this string text)
        {
            if ((object)text == null) return default;
            fixed (char* characters = text) return new ReadOnlySpan<char>(characters, text.Length);
        }

        public static ReadOnlySpan<char> AsSpan(this string text, int start) => AsSpan(text).Slice(start);
        public static ReadOnlySpan<char> AsSpan(this string text, int start, int length) => AsSpan(text).Slice(start, length);

        public static bool SequenceEqual<T>(this Span<T> span, ReadOnlySpan<T> other) => SequenceEqual((ReadOnlySpan<T>)span, other);

        public static bool SequenceEqual<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> other)
        {
            if (span.Length != other.Length) return false;
            for (int index = 0; index < span.Length; index++)
            {
                if (!EqualityComparer<T>.Default.Equals(span[index], other[index])) return false;
            }
            return true;
        }

        public static bool StartsWith<T>(this Span<T> span, ReadOnlySpan<T> value) => StartsWith((ReadOnlySpan<T>)span, value);

        public static bool StartsWith<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value) =>
            value.Length <= span.Length && span.Slice(0, value.Length).SequenceEqual(value);

        public static bool EndsWith<T>(this Span<T> span, ReadOnlySpan<T> value) => EndsWith((ReadOnlySpan<T>)span, value);

        public static bool EndsWith<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value) =>
            value.Length <= span.Length && span.Slice(span.Length - value.Length).SequenceEqual(value);
    }
}
