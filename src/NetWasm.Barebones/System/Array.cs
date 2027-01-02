// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Generic;

namespace System
{
    public abstract partial class Array
    {
        internal const int IntrosortSizeThreshold = 16;

        public static void Sort<T>(T[] array) => Checked(array).Sort();
        public static void Sort<T>(T[] array, int index, int length) => Checked(array).Slice(index, length).Sort();
        public static void Sort<TKey, TValue>(TKey[] keys, TValue[] items) => Checked(keys).Sort(Checked(items).Slice(0, keys.Length));

        public static int BinarySearch<T>(T[] array, T value) => ((ReadOnlySpan<T>)Checked(array)).BinarySearch(value, default(DefaultOrder<T>));

        public static int IndexOf<T>(T[] array, T value) => ((ReadOnlySpan<T>)Checked(array)).IndexOf(value);
        public static int LastIndexOf<T>(T[] array, T value) => ((ReadOnlySpan<T>)Checked(array)).LastIndexOf(value);

        public static void Reverse<T>(T[] array) => Checked(array).Reverse();
        public static void Reverse<T>(T[] array, int index, int length) => Checked(array).Slice(index, length).Reverse();

        public static void Fill<T>(T[] array, T value) => Checked(array).Fill(value);
        public static void Fill<T>(T[] array, T value, int startIndex, int count) => Checked(array).Slice(startIndex, count).Fill(value);

        // A span of null is empty, and these ask for an array.
        private static Span<T> Checked<T>(T[] array)
        {
            if (array == null) TrapRuntime.Trap();
            return new Span<T>(array);
        }
    }
}
