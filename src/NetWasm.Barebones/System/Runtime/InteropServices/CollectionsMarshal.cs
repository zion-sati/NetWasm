// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System.Runtime.InteropServices
{
    public static class CollectionsMarshal
    {
        // The span is of memory that the list frees when it grows.
        public static Span<T> AsSpan<T>(List<T> list) => list == null ? default : list.Items;

        // The elements that this adds are not set.
        public static void SetCount<T>(List<T> list, int count) => list.SetCount(count);

        // Null when the dictionary has no such key. A new key may move the value.
        public static unsafe ref TValue GetValueRefOrNullRef<TKey, TValue>(Dictionary<TKey, TValue> dictionary, TKey key)
        {
            var entry = dictionary.Find(key);
            if (entry == null) return ref Unsafe.NullRef<TValue>();
            return ref entry->Value;
        }

        public static ref TValue GetValueRefOrAddDefault<TKey, TValue>(Dictionary<TKey, TValue> dictionary, TKey key, out bool exists) =>
            ref dictionary.GetOrAdd(key, out exists);
    }
}
