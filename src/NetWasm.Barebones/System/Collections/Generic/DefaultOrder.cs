// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Collections.Generic
{
    // Comparer<T>.Default as a value, which takes no memory.
    internal readonly unsafe struct DefaultOrder<T> : IComparer<T>
    {
        public int Compare(T x, T y) => Comparer<T>.Default.Compare(x, y);

        // .NET sorts what is not a number to the front first, and which of 0 and -0 comes first afterwards depends on it.
        internal static int MoveNansToFront<TValue>(Span<T> keys, Span<TValue> items)
        {
            if (typeof(T) != typeof(double) && typeof(T) != typeof(float)) return 0;
            int left = 0;
            for (int index = 0; index < keys.Length; index++)
            {
                T key = keys[index];
                if (typeof(T) == typeof(double) ? !double.IsNaN(*(double*)&key) : !float.IsNaN(*(float*)&key)) continue;
                (keys[index], keys[left]) = (keys[left], key);
                if (index < items.Length) (items[index], items[left]) = (items[left], items[index]);
                left++;
            }
            return left;
        }
    }
}
