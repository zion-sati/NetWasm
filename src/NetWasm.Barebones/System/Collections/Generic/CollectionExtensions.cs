// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Collections.Generic
{
    public static class CollectionExtensions
    {
        public static void AddRange<T>(this List<T> list, params ReadOnlySpan<T> source) => list.InsertRange(list.Count, source);

        public static void InsertRange<T>(this List<T> list, int index, params ReadOnlySpan<T> source) => list.InsertRange(index, source);

        public static void CopyTo<T>(this List<T> list, Span<T> destination) => list.Items.CopyTo(destination);

        public static TValue GetValueOrDefault<TKey, TValue>(this Dictionary<TKey, TValue> dictionary, TKey key) =>
            dictionary.GetValueOrDefault(key, default);

        public static TValue GetValueOrDefault<TKey, TValue>(this Dictionary<TKey, TValue> dictionary, TKey key, TValue defaultValue) =>
            dictionary.TryGetValue(key, out TValue value) ? value : defaultValue;
    }
}
