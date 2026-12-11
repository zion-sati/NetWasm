// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Wasm;

namespace System.Collections.Generic
{
    // NetWasm: the default sort of 16-, 32- and 64-bit integer keys with Wasm SIMD128 (8-bit keys would need a pack table
    // of 64K entries). Sorted integers have one order, so any
    // algorithm returns the array desktop .NET's introsort returns; only keys-only sorts come here, since with items the
    // algorithm decides where the items of equal keys go. Each call is routed by its keys: fewer than MinimumLength stay
    // with the port's introsort, which sorts them by insertion; from SampledLength, keys nearly sorted by Samples adjacent
    // pairs stay there too, since its branches predict well there, keys that never fall are left and keys that never
    // rise are reversed; the rest take a quicksort whose partition compares
    // a vector of keys with the pivot and packs its lanes with a swizzle, without branches (Bramas 2017's in-place
    // scheme, with a swizzle table where AVX-512 has a compress store). It picks ninther pivots, sends keys equal to the
    // key before a range left when the pivot equals it (pdqsort's rule, so equal keys end in one pass), checks each range
    // for order, falls back to heapsort past introsort's depth limit, and sorts 9 to 16 32-bit keys with a vector sorting
    // network.
    internal static class WasmSimdSort
    {
        // The port's introsort sorts 16 keys and under by insertion; from here it would partition, which the vectors beat
        // on keys it has not seen sorted.
        private const int MinimumLength = 17;

        // From this many keys the routing samples for keys already in order, or nearly; below it the samples cost more
        // than they find, and the quicksort's check of each range for order still finds sorted keys.
        private const int SampledLength = 1024;

        private const int Samples = 64;

        // At most this many sampled pairs out of order (or in order) is a nearly sorted (or reversed) range.
        private const int NearlySorted = 4;

        private const int SmallLength = 16;

        // Larger ranges take a ninther pivot.
        private const int NintherLength = 128;

        // Sorts keys and returns true when T is an integer type sorted here and the keys are not left to the port.
        // Inlined, it leaves other types nothing and fewer keys one test; the rest stays out of the caller, whose
        // prologue would otherwise save the registers it uses on every sort.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TrySort<T>(Span<T> keys) => Serves<T>() && keys.Length >= MinimumLength && Route(keys);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool Serves<T>() =>
            typeof(T) == typeof(int) || typeof(T) == typeof(uint) || typeof(T) == typeof(short) ||
            typeof(T) == typeof(ushort) || typeof(T) == typeof(char) || typeof(T) == typeof(long) ||
            typeof(T) == typeof(ulong) || typeof(T) == typeof(nint) || typeof(T) == typeof(nuint);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Route<T>(Span<T> keys)
        {
            if (typeof(T) == typeof(int) || (typeof(T) == typeof(nint) && IntPtr.Size == 4))
            {
                return TrySort<int, Int32Keys>(As<T, int>(keys));
            }
            if (typeof(T) == typeof(uint) || (typeof(T) == typeof(nuint) && IntPtr.Size == 4))
            {
                return TrySort<uint, UInt32Keys>(As<T, uint>(keys));
            }
            if (typeof(T) == typeof(long) || (typeof(T) == typeof(nint) && IntPtr.Size == 8))
            {
                return TrySort<long, Int64Keys>(As<T, long>(keys));
            }
            if (typeof(T) == typeof(ulong) || (typeof(T) == typeof(nuint) && IntPtr.Size == 8))
            {
                return TrySort<ulong, UInt64Keys>(As<T, ulong>(keys));
            }
            if (typeof(T) == typeof(short))
            {
                return TrySort<short, Int16Keys>(As<T, short>(keys));
            }
            if (typeof(T) == typeof(ushort) || typeof(T) == typeof(char))
            {
                return TrySort<ushort, UInt16Keys>(As<T, ushort>(keys));
            }
            return false;
        }

        private static Span<TTo> As<TFrom, TTo>(Span<TFrom> keys) =>
            MemoryMarshal.CreateSpan(ref Unsafe.As<TFrom, TTo>(ref MemoryMarshal.GetReference(keys)), keys.Length);

        private static bool TrySort<TKey, TKeys>(Span<TKey> keys)
            where TKey : unmanaged, IBinaryInteger<TKey>, IMinMaxValue<TKey>
            where TKeys : IVectorKeys<TKey>
        {
            if (keys.Length >= SampledLength)
            {
                var stride = keys.Length / Samples;
                var falls = 0;
                var rises = 0;
                for (var sample = 0; sample < Samples; sample++)
                {
                    var at = sample * stride;
                    if (keys[at] > keys[at + 1])
                    {
                        falls++;
                    }
                    else if (keys[at] < keys[at + 1])
                    {
                        rises++;
                    }
                }
                if (rises == 0 && NeverRises(keys))
                {
                    keys.Reverse();
                    return true;
                }
                if (falls == 0 && NeverFalls(keys, 0, keys.Length))
                {
                    return true;
                }
                if (falls <= NearlySorted || rises <= NearlySorted)
                {
                    return false;
                }
            }
            Sort<TKey, TKeys>(keys, 0, keys.Length, 2 * (BitOperations.Log2((uint)keys.Length) + 1));
            return true;
        }

        private static bool NeverRises<TKey>(Span<TKey> keys) where TKey : unmanaged, IBinaryInteger<TKey>
        {
            for (var i = 1; i < keys.Length; i++)
            {
                if (keys[i - 1] < keys[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static bool NeverFalls<TKey>(Span<TKey> keys, int lo, int end) where TKey : unmanaged, IBinaryInteger<TKey>
        {
            for (var i = lo + 1; i < end; i++)
            {
                if (keys[i - 1] > keys[i])
                {
                    return false;
                }
            }
            return true;
        }

        private static void Sort<TKey, TKeys>(Span<TKey> keys, int lo, int end, int depth)
            where TKey : unmanaged, IBinaryInteger<TKey>, IMinMaxValue<TKey>
            where TKeys : IVectorKeys<TKey>
        {
            while (end - lo > SmallLength)
            {
                if (NeverFalls(keys, lo, end))
                {
                    return;
                }
                if (depth-- == 0)
                {
                    HeapSort(keys.Slice(lo, end - lo));
                    return;
                }
                var length = end - lo;
                var mid = lo + (length >> 1);
                ref var origin = ref MemoryMarshal.GetReference(keys);
                if (length > NintherLength)
                {
                    var step = length >> 3;
                    Sort3(ref origin, lo, lo + step, lo + 2 * step);
                    Sort3(ref origin, mid - step, mid, mid + step);
                    Sort3(ref origin, end - 1 - 2 * step, end - 1 - step, end - 1);
                    Sort3(ref origin, lo + step, mid, end - 1 - step);
                }
                else
                {
                    Sort3(ref origin, lo, mid, end - 1);
                }
                var pivot = keys[mid];
                Swap(ref origin, mid, end - 1);
                // Every key in the range is at least the key before it. When the pivot equals that key, the keys equal
                // to it, those below pivot + 1, go left, where they are in place; a pivot of the largest key then means
                // every key equals it.
                var equalLeft = lo > 0 && keys[lo - 1] == pivot;
                if (equalLeft && pivot == TKey.MaxValue)
                {
                    return;
                }
                var boundary = Partition<TKey, TKeys>(keys, lo, end - 1, equalLeft ? pivot + TKey.One : pivot);
                Swap(ref origin, boundary, end - 1);
                if (equalLeft)
                {
                    lo = boundary + 1;
                    continue;
                }
                Sort<TKey, TKeys>(keys, boundary + 1, end, depth);
                end = boundary;
            }
            TKeys.SortSmall(keys.Slice(lo, end - lo));
        }

        // Moves the keys of [start, end) below bound to its front and returns where the rest start. The two vectors
        // read first leave room at both ends; each vector read next comes from the end with less room, so both ends
        // have a vector's room when it is stored whole at both: packed, its left lanes come first at the front and its
        // other lanes last at the back.
        private static int Partition<TKey, TKeys>(Span<TKey> keys, int start, int end, TKey bound)
            where TKey : unmanaged, IBinaryInteger<TKey>
            where TKeys : IVectorKeys<TKey>
        {
            var lanes = Vector128<TKey>.Count;
            if (end - start < 2 * lanes)
            {
                return ScalarPartition(keys, start, end, bound);
            }
            ref var origin = ref MemoryMarshal.GetReference(keys);
            var bounds = Vector128.Create(bound);
            var first = Vector128.LoadUnsafe(ref origin, (nuint)start);
            var last = Vector128.LoadUnsafe(ref origin, (nuint)(end - lanes));
            int readLeft = start + lanes, readRight = end - lanes, writeLeft = start, writeRight = end;
            while (readRight - readLeft >= lanes)
            {
                Vector128<TKey> values;
                if (readLeft - writeLeft <= writeRight - readRight)
                {
                    values = Vector128.LoadUnsafe(ref origin, (nuint)readLeft);
                    readLeft += lanes;
                }
                else
                {
                    readRight -= lanes;
                    values = Vector128.LoadUnsafe(ref origin, (nuint)readRight);
                }
                Store<TKey, TKeys>(ref origin, values, bounds, ref writeLeft, ref writeRight);
            }
            // Fewer than a vector's keys are left unread; copied out, they leave [writeLeft, writeRight) all free.
            Span<TKey> rest = stackalloc TKey[Vector128<TKey>.Count - 1];
            var count = readRight - readLeft;
            keys.Slice(readLeft, count).CopyTo(rest);
            foreach (var key in rest.Slice(0, count))
            {
                if (key < bound)
                {
                    keys[writeLeft++] = key;
                }
                else
                {
                    keys[--writeRight] = key;
                }
            }
            Store<TKey, TKeys>(ref origin, first, bounds, ref writeLeft, ref writeRight);
            Store<TKey, TKeys>(ref origin, last, bounds, ref writeLeft, ref writeRight);
            return writeLeft;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Store<TKey, TKeys>(
            ref TKey origin, Vector128<TKey> values, Vector128<TKey> bounds, ref int writeLeft, ref int writeRight)
            where TKey : unmanaged
            where TKeys : IVectorKeys<TKey>
        {
            var mask = TKeys.Below(values, bounds);
            var row = Vector128.LoadUnsafe(ref MemoryMarshal.GetReference(TKeys.Pack), (nuint)(mask * 16));
            var packed = PackedSimd.Swizzle(values.AsByte(), row).As<byte, TKey>();
            var left = BitOperations.PopCount((uint)mask);
            packed.StoreUnsafe(ref origin, (nuint)writeLeft);
            packed.StoreUnsafe(ref origin, (nuint)(writeRight - Vector128<TKey>.Count));
            writeLeft += left;
            writeRight -= Vector128<TKey>.Count - left;
        }

        private static int ScalarPartition<TKey>(Span<TKey> keys, int start, int end, TKey bound)
            where TKey : unmanaged, IBinaryInteger<TKey>
        {
            ref var origin = ref MemoryMarshal.GetReference(keys);
            var write = start;
            for (var index = start; index < end; index++)
            {
                if (keys[index] < bound)
                {
                    Swap(ref origin, write, index);
                    write++;
                }
            }
            return write;
        }

        // The keys at indices a, b and c (within the keys origin starts) in order. Indices come from the ranges being
        // sorted, so these read no bounds.
        private static void Sort3<TKey>(ref TKey origin, int a, int b, int c) where TKey : unmanaged, IBinaryInteger<TKey>
        {
            SwapIfGreater(ref origin, a, b);
            SwapIfGreater(ref origin, b, c);
            SwapIfGreater(ref origin, a, b);
        }

        private static void SwapIfGreater<TKey>(ref TKey origin, int i, int j) where TKey : unmanaged, IBinaryInteger<TKey>
        {
            if (Unsafe.Add(ref origin, i) > Unsafe.Add(ref origin, j))
            {
                Swap(ref origin, i, j);
            }
        }

        private static void Swap<TKey>(ref TKey origin, int i, int j) where TKey : unmanaged =>
            (Unsafe.Add(ref origin, i), Unsafe.Add(ref origin, j)) = (Unsafe.Add(ref origin, j), Unsafe.Add(ref origin, i));

        internal static void InsertionSort<TKey>(Span<TKey> keys) where TKey : unmanaged, IBinaryInteger<TKey>
        {
            for (var i = 0; i < keys.Length - 1; i++)
            {
                var key = keys[i + 1];
                var j = i;
                while (j >= 0 && key < keys[j])
                {
                    keys[j + 1] = keys[j];
                    j--;
                }
                keys[j + 1] = key;
            }
        }

        private static void HeapSort<TKey>(Span<TKey> keys) where TKey : unmanaged, IBinaryInteger<TKey>
        {
            var n = keys.Length;
            for (var i = n >> 1; i >= 1; i--)
            {
                DownHeap(keys, i, n);
            }
            for (var i = n; i > 1; i--)
            {
                Swap(ref MemoryMarshal.GetReference(keys), 0, i - 1);
                DownHeap(keys, 1, i - 1);
            }
        }

        private static void DownHeap<TKey>(Span<TKey> keys, int i, int n) where TKey : unmanaged, IBinaryInteger<TKey>
        {
            var key = keys[i - 1];
            while (i <= n >> 1)
            {
                var child = 2 * i;
                if (child < n && keys[child - 1] < keys[child])
                {
                    child++;
                }
                if (!(key < keys[child - 1]))
                {
                    break;
                }
                keys[i - 1] = keys[child - 1];
                i = child;
            }
            keys[i - 1] = key;
        }

        // Up to 16 32-bit keys, padded with the largest key to four vectors: each vector sorted by three compare-exchange
        // stages, then two bitonic merges.
        internal static void SortSmall32<TKey, TKeys>(Span<TKey> keys)
            where TKey : unmanaged, IBinaryInteger<TKey>, IMinMaxValue<TKey>
            where TKeys : INetworkKeys<TKey>
        {
            if (keys.Length <= 8)
            {
                InsertionSort(keys);
                return;
            }
            Span<TKey> buffer = stackalloc TKey[SmallLength];
            buffer.Fill(TKey.MaxValue);
            keys.CopyTo(buffer);
            ref var start = ref MemoryMarshal.GetReference(buffer);
            var v0 = Sort4<TKey, TKeys>(Vector128.LoadUnsafe(ref start, 0));
            var v1 = Sort4<TKey, TKeys>(Vector128.LoadUnsafe(ref start, 4));
            var v2 = Sort4<TKey, TKeys>(Vector128.LoadUnsafe(ref start, 8));
            var v3 = Sort4<TKey, TKeys>(Vector128.LoadUnsafe(ref start, 12));
            Merge<TKey, TKeys>(ref v0, ref v1);
            Merge<TKey, TKeys>(ref v2, ref v3);
            var r2 = Reverse(v3);
            var r3 = Reverse(v2);
            var l0 = TKeys.Min(v0, r2);
            var h0 = TKeys.Max(v0, r2);
            var l1 = TKeys.Min(v1, r3);
            var h1 = TKeys.Max(v1, r3);
            Clean8<TKey, TKeys>(ref l0, ref l1);
            Clean8<TKey, TKeys>(ref h0, ref h1);
            l0.StoreUnsafe(ref start, 0);
            l1.StoreUnsafe(ref start, 4);
            h0.StoreUnsafe(ref start, 8);
            h1.StoreUnsafe(ref start, 12);
            buffer.Slice(0, keys.Length).CopyTo(keys);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<TKey> Lanes<TKey>(Vector128<TKey> v, Vector128<int> indices) where TKey : unmanaged =>
            Vector128.Shuffle(v.AsInt32(), indices).As<int, TKey>();

        // Each lane the mask selects takes the smaller of it and its partner, the others the larger.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<TKey> Exchange<TKey, TKeys>(Vector128<TKey> v, Vector128<int> partners, Vector128<int> lower)
            where TKey : unmanaged
            where TKeys : INetworkKeys<TKey>
        {
            var partner = Lanes(v, partners);
            return Vector128.ConditionalSelect(lower.As<int, TKey>(), TKeys.Min(v, partner), TKeys.Max(v, partner));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<TKey> Sort4<TKey, TKeys>(Vector128<TKey> v)
            where TKey : unmanaged
            where TKeys : INetworkKeys<TKey>
        {
            v = Exchange<TKey, TKeys>(v, Vector128.Create(1, 0, 3, 2), Vector128.Create(-1, 0, -1, 0));
            v = Exchange<TKey, TKeys>(v, Vector128.Create(2, 3, 0, 1), Vector128.Create(-1, -1, 0, 0));
            return Exchange<TKey, TKeys>(v, Vector128.Create(0, 2, 1, 3), Vector128.Create(0, -1, 0, 0));
        }

        // A bitonic vector of four, sorted.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<TKey> Clean4<TKey, TKeys>(Vector128<TKey> v)
            where TKey : unmanaged
            where TKeys : INetworkKeys<TKey>
        {
            v = Exchange<TKey, TKeys>(v, Vector128.Create(2, 3, 0, 1), Vector128.Create(-1, -1, 0, 0));
            return Exchange<TKey, TKeys>(v, Vector128.Create(1, 0, 3, 2), Vector128.Create(-1, 0, -1, 0));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static Vector128<TKey> Reverse<TKey>(Vector128<TKey> v) where TKey : unmanaged =>
            Lanes(v, Vector128.Create(3, 2, 1, 0));

        // Two sorted vectors become one sorted run of eight, a low, b high.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Merge<TKey, TKeys>(ref Vector128<TKey> a, ref Vector128<TKey> b)
            where TKey : unmanaged
            where TKeys : INetworkKeys<TKey>
        {
            var reversed = Reverse(b);
            var low = TKeys.Min(a, reversed);
            var high = TKeys.Max(a, reversed);
            a = Clean4<TKey, TKeys>(low);
            b = Clean4<TKey, TKeys>(high);
        }

        // A bitonic run of eight, sorted.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void Clean8<TKey, TKeys>(ref Vector128<TKey> a, ref Vector128<TKey> b)
            where TKey : unmanaged
            where TKeys : INetworkKeys<TKey>
        {
            var low = TKeys.Min(a, b);
            var high = TKeys.Max(a, b);
            a = Clean4<TKey, TKeys>(low);
            b = Clean4<TKey, TKeys>(high);
        }


        // One key type's lane operations, pack table and small sort.
        internal interface IVectorKeys<TKey> where TKey : unmanaged
        {
            // The lanes below the bound, as a bitmask with lane 0 lowest.
            static abstract int Below(Vector128<TKey> values, Vector128<TKey> bounds);

            // For each mask, sixteen byte indices that pack the lanes it selects first, in order, then the others, in
            // order.
            static abstract ReadOnlySpan<byte> Pack { get; }

            // Sorts up to 16 keys.
            static abstract void SortSmall(Span<TKey> keys);
        }

        // Keys whose lanes have a minimum and a maximum, which the sorting network needs.
        internal interface INetworkKeys<TKey> : IVectorKeys<TKey> where TKey : unmanaged
        {
            static abstract Vector128<TKey> Min(Vector128<TKey> left, Vector128<TKey> right);

            static abstract Vector128<TKey> Max(Vector128<TKey> left, Vector128<TKey> right);
        }

        private readonly struct Int32Keys : INetworkKeys<int>
        {
            public static int Below(Vector128<int> values, Vector128<int> bounds) =>
                PackedSimd.Bitmask(PackedSimd.CompareLessThan(values, bounds));

            public static Vector128<int> Min(Vector128<int> left, Vector128<int> right) => PackedSimd.Min(left, right);

            public static Vector128<int> Max(Vector128<int> left, Vector128<int> right) => PackedSimd.Max(left, right);

            public static ReadOnlySpan<byte> Pack => FourLanes;

            public static void SortSmall(Span<int> keys) => SortSmall32<int, Int32Keys>(keys);
        }

        private readonly struct UInt32Keys : INetworkKeys<uint>
        {
            public static int Below(Vector128<uint> values, Vector128<uint> bounds) =>
                PackedSimd.Bitmask(PackedSimd.CompareLessThan(values, bounds));

            public static Vector128<uint> Min(Vector128<uint> left, Vector128<uint> right) => PackedSimd.Min(left, right);

            public static Vector128<uint> Max(Vector128<uint> left, Vector128<uint> right) => PackedSimd.Max(left, right);

            public static ReadOnlySpan<byte> Pack => FourLanes;

            public static void SortSmall(Span<uint> keys) => SortSmall32<uint, UInt32Keys>(keys);
        }

        // Wasm has no 64-bit lane minimum or maximum, so these sort short runs by insertion; their unsigned compare is the
        // signed one with both sign bits flipped.
        private readonly struct Int64Keys : IVectorKeys<long>
        {
            public static int Below(Vector128<long> values, Vector128<long> bounds) =>
                PackedSimd.Bitmask(PackedSimd.CompareLessThan(values, bounds));

            public static ReadOnlySpan<byte> Pack => TwoLanes;

            public static void SortSmall(Span<long> keys) => InsertionSort(keys);
        }

        private readonly struct UInt64Keys : IVectorKeys<ulong>
        {
            public static int Below(Vector128<ulong> values, Vector128<ulong> bounds) =>
                PackedSimd.Bitmask(PackedSimd.CompareLessThan(values, bounds));

            public static ReadOnlySpan<byte> Pack => TwoLanes;

            public static void SortSmall(Span<ulong> keys) => InsertionSort(keys);
        }

        private readonly struct Int16Keys : IVectorKeys<short>
        {
            public static int Below(Vector128<short> values, Vector128<short> bounds) =>
                PackedSimd.Bitmask(PackedSimd.CompareLessThan(values, bounds));

            public static ReadOnlySpan<byte> Pack => EightLanes;

            public static void SortSmall(Span<short> keys) => InsertionSort(keys);
        }

        private readonly struct UInt16Keys : IVectorKeys<ushort>
        {
            public static int Below(Vector128<ushort> values, Vector128<ushort> bounds) =>
                PackedSimd.Bitmask(PackedSimd.CompareLessThan(values, bounds));

            public static ReadOnlySpan<byte> Pack => EightLanes;

            public static void SortSmall(Span<ushort> keys) => InsertionSort(keys);
        }

        // Two 64-bit lanes: 4 masks.
        private static ReadOnlySpan<byte> TwoLanes =>
            [
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                8, 9, 10, 11, 12, 13, 14, 15, 0, 1, 2, 3, 4, 5, 6, 7,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15
            ];

        // Four 32-bit lanes: 16 masks.
        private static ReadOnlySpan<byte> FourLanes =>
            [
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                4, 5, 6, 7, 0, 1, 2, 3, 8, 9, 10, 11, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                8, 9, 10, 11, 0, 1, 2, 3, 4, 5, 6, 7, 12, 13, 14, 15,
                0, 1, 2, 3, 8, 9, 10, 11, 4, 5, 6, 7, 12, 13, 14, 15,
                4, 5, 6, 7, 8, 9, 10, 11, 0, 1, 2, 3, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                12, 13, 14, 15, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11,
                0, 1, 2, 3, 12, 13, 14, 15, 4, 5, 6, 7, 8, 9, 10, 11,
                4, 5, 6, 7, 12, 13, 14, 15, 0, 1, 2, 3, 8, 9, 10, 11,
                0, 1, 2, 3, 4, 5, 6, 7, 12, 13, 14, 15, 8, 9, 10, 11,
                8, 9, 10, 11, 12, 13, 14, 15, 0, 1, 2, 3, 4, 5, 6, 7,
                0, 1, 2, 3, 8, 9, 10, 11, 12, 13, 14, 15, 4, 5, 6, 7,
                4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 0, 1, 2, 3,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15
            ];

        // Eight 16-bit lanes: 256 masks.
        private static ReadOnlySpan<byte> EightLanes =>
            [
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                2, 3, 0, 1, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                4, 5, 0, 1, 2, 3, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                0, 1, 4, 5, 2, 3, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                2, 3, 4, 5, 0, 1, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                6, 7, 0, 1, 2, 3, 4, 5, 8, 9, 10, 11, 12, 13, 14, 15,
                0, 1, 6, 7, 2, 3, 4, 5, 8, 9, 10, 11, 12, 13, 14, 15,
                2, 3, 6, 7, 0, 1, 4, 5, 8, 9, 10, 11, 12, 13, 14, 15,
                0, 1, 2, 3, 6, 7, 4, 5, 8, 9, 10, 11, 12, 13, 14, 15,
                4, 5, 6, 7, 0, 1, 2, 3, 8, 9, 10, 11, 12, 13, 14, 15,
                0, 1, 4, 5, 6, 7, 2, 3, 8, 9, 10, 11, 12, 13, 14, 15,
                2, 3, 4, 5, 6, 7, 0, 1, 8, 9, 10, 11, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                8, 9, 0, 1, 2, 3, 4, 5, 6, 7, 10, 11, 12, 13, 14, 15,
                0, 1, 8, 9, 2, 3, 4, 5, 6, 7, 10, 11, 12, 13, 14, 15,
                2, 3, 8, 9, 0, 1, 4, 5, 6, 7, 10, 11, 12, 13, 14, 15,
                0, 1, 2, 3, 8, 9, 4, 5, 6, 7, 10, 11, 12, 13, 14, 15,
                4, 5, 8, 9, 0, 1, 2, 3, 6, 7, 10, 11, 12, 13, 14, 15,
                0, 1, 4, 5, 8, 9, 2, 3, 6, 7, 10, 11, 12, 13, 14, 15,
                2, 3, 4, 5, 8, 9, 0, 1, 6, 7, 10, 11, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 8, 9, 6, 7, 10, 11, 12, 13, 14, 15,
                6, 7, 8, 9, 0, 1, 2, 3, 4, 5, 10, 11, 12, 13, 14, 15,
                0, 1, 6, 7, 8, 9, 2, 3, 4, 5, 10, 11, 12, 13, 14, 15,
                2, 3, 6, 7, 8, 9, 0, 1, 4, 5, 10, 11, 12, 13, 14, 15,
                0, 1, 2, 3, 6, 7, 8, 9, 4, 5, 10, 11, 12, 13, 14, 15,
                4, 5, 6, 7, 8, 9, 0, 1, 2, 3, 10, 11, 12, 13, 14, 15,
                0, 1, 4, 5, 6, 7, 8, 9, 2, 3, 10, 11, 12, 13, 14, 15,
                2, 3, 4, 5, 6, 7, 8, 9, 0, 1, 10, 11, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                10, 11, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 12, 13, 14, 15,
                0, 1, 10, 11, 2, 3, 4, 5, 6, 7, 8, 9, 12, 13, 14, 15,
                2, 3, 10, 11, 0, 1, 4, 5, 6, 7, 8, 9, 12, 13, 14, 15,
                0, 1, 2, 3, 10, 11, 4, 5, 6, 7, 8, 9, 12, 13, 14, 15,
                4, 5, 10, 11, 0, 1, 2, 3, 6, 7, 8, 9, 12, 13, 14, 15,
                0, 1, 4, 5, 10, 11, 2, 3, 6, 7, 8, 9, 12, 13, 14, 15,
                2, 3, 4, 5, 10, 11, 0, 1, 6, 7, 8, 9, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 10, 11, 6, 7, 8, 9, 12, 13, 14, 15,
                6, 7, 10, 11, 0, 1, 2, 3, 4, 5, 8, 9, 12, 13, 14, 15,
                0, 1, 6, 7, 10, 11, 2, 3, 4, 5, 8, 9, 12, 13, 14, 15,
                2, 3, 6, 7, 10, 11, 0, 1, 4, 5, 8, 9, 12, 13, 14, 15,
                0, 1, 2, 3, 6, 7, 10, 11, 4, 5, 8, 9, 12, 13, 14, 15,
                4, 5, 6, 7, 10, 11, 0, 1, 2, 3, 8, 9, 12, 13, 14, 15,
                0, 1, 4, 5, 6, 7, 10, 11, 2, 3, 8, 9, 12, 13, 14, 15,
                2, 3, 4, 5, 6, 7, 10, 11, 0, 1, 8, 9, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 10, 11, 8, 9, 12, 13, 14, 15,
                8, 9, 10, 11, 0, 1, 2, 3, 4, 5, 6, 7, 12, 13, 14, 15,
                0, 1, 8, 9, 10, 11, 2, 3, 4, 5, 6, 7, 12, 13, 14, 15,
                2, 3, 8, 9, 10, 11, 0, 1, 4, 5, 6, 7, 12, 13, 14, 15,
                0, 1, 2, 3, 8, 9, 10, 11, 4, 5, 6, 7, 12, 13, 14, 15,
                4, 5, 8, 9, 10, 11, 0, 1, 2, 3, 6, 7, 12, 13, 14, 15,
                0, 1, 4, 5, 8, 9, 10, 11, 2, 3, 6, 7, 12, 13, 14, 15,
                2, 3, 4, 5, 8, 9, 10, 11, 0, 1, 6, 7, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 8, 9, 10, 11, 6, 7, 12, 13, 14, 15,
                6, 7, 8, 9, 10, 11, 0, 1, 2, 3, 4, 5, 12, 13, 14, 15,
                0, 1, 6, 7, 8, 9, 10, 11, 2, 3, 4, 5, 12, 13, 14, 15,
                2, 3, 6, 7, 8, 9, 10, 11, 0, 1, 4, 5, 12, 13, 14, 15,
                0, 1, 2, 3, 6, 7, 8, 9, 10, 11, 4, 5, 12, 13, 14, 15,
                4, 5, 6, 7, 8, 9, 10, 11, 0, 1, 2, 3, 12, 13, 14, 15,
                0, 1, 4, 5, 6, 7, 8, 9, 10, 11, 2, 3, 12, 13, 14, 15,
                2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 0, 1, 12, 13, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                12, 13, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 14, 15,
                0, 1, 12, 13, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 14, 15,
                2, 3, 12, 13, 0, 1, 4, 5, 6, 7, 8, 9, 10, 11, 14, 15,
                0, 1, 2, 3, 12, 13, 4, 5, 6, 7, 8, 9, 10, 11, 14, 15,
                4, 5, 12, 13, 0, 1, 2, 3, 6, 7, 8, 9, 10, 11, 14, 15,
                0, 1, 4, 5, 12, 13, 2, 3, 6, 7, 8, 9, 10, 11, 14, 15,
                2, 3, 4, 5, 12, 13, 0, 1, 6, 7, 8, 9, 10, 11, 14, 15,
                0, 1, 2, 3, 4, 5, 12, 13, 6, 7, 8, 9, 10, 11, 14, 15,
                6, 7, 12, 13, 0, 1, 2, 3, 4, 5, 8, 9, 10, 11, 14, 15,
                0, 1, 6, 7, 12, 13, 2, 3, 4, 5, 8, 9, 10, 11, 14, 15,
                2, 3, 6, 7, 12, 13, 0, 1, 4, 5, 8, 9, 10, 11, 14, 15,
                0, 1, 2, 3, 6, 7, 12, 13, 4, 5, 8, 9, 10, 11, 14, 15,
                4, 5, 6, 7, 12, 13, 0, 1, 2, 3, 8, 9, 10, 11, 14, 15,
                0, 1, 4, 5, 6, 7, 12, 13, 2, 3, 8, 9, 10, 11, 14, 15,
                2, 3, 4, 5, 6, 7, 12, 13, 0, 1, 8, 9, 10, 11, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 12, 13, 8, 9, 10, 11, 14, 15,
                8, 9, 12, 13, 0, 1, 2, 3, 4, 5, 6, 7, 10, 11, 14, 15,
                0, 1, 8, 9, 12, 13, 2, 3, 4, 5, 6, 7, 10, 11, 14, 15,
                2, 3, 8, 9, 12, 13, 0, 1, 4, 5, 6, 7, 10, 11, 14, 15,
                0, 1, 2, 3, 8, 9, 12, 13, 4, 5, 6, 7, 10, 11, 14, 15,
                4, 5, 8, 9, 12, 13, 0, 1, 2, 3, 6, 7, 10, 11, 14, 15,
                0, 1, 4, 5, 8, 9, 12, 13, 2, 3, 6, 7, 10, 11, 14, 15,
                2, 3, 4, 5, 8, 9, 12, 13, 0, 1, 6, 7, 10, 11, 14, 15,
                0, 1, 2, 3, 4, 5, 8, 9, 12, 13, 6, 7, 10, 11, 14, 15,
                6, 7, 8, 9, 12, 13, 0, 1, 2, 3, 4, 5, 10, 11, 14, 15,
                0, 1, 6, 7, 8, 9, 12, 13, 2, 3, 4, 5, 10, 11, 14, 15,
                2, 3, 6, 7, 8, 9, 12, 13, 0, 1, 4, 5, 10, 11, 14, 15,
                0, 1, 2, 3, 6, 7, 8, 9, 12, 13, 4, 5, 10, 11, 14, 15,
                4, 5, 6, 7, 8, 9, 12, 13, 0, 1, 2, 3, 10, 11, 14, 15,
                0, 1, 4, 5, 6, 7, 8, 9, 12, 13, 2, 3, 10, 11, 14, 15,
                2, 3, 4, 5, 6, 7, 8, 9, 12, 13, 0, 1, 10, 11, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 12, 13, 10, 11, 14, 15,
                10, 11, 12, 13, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 14, 15,
                0, 1, 10, 11, 12, 13, 2, 3, 4, 5, 6, 7, 8, 9, 14, 15,
                2, 3, 10, 11, 12, 13, 0, 1, 4, 5, 6, 7, 8, 9, 14, 15,
                0, 1, 2, 3, 10, 11, 12, 13, 4, 5, 6, 7, 8, 9, 14, 15,
                4, 5, 10, 11, 12, 13, 0, 1, 2, 3, 6, 7, 8, 9, 14, 15,
                0, 1, 4, 5, 10, 11, 12, 13, 2, 3, 6, 7, 8, 9, 14, 15,
                2, 3, 4, 5, 10, 11, 12, 13, 0, 1, 6, 7, 8, 9, 14, 15,
                0, 1, 2, 3, 4, 5, 10, 11, 12, 13, 6, 7, 8, 9, 14, 15,
                6, 7, 10, 11, 12, 13, 0, 1, 2, 3, 4, 5, 8, 9, 14, 15,
                0, 1, 6, 7, 10, 11, 12, 13, 2, 3, 4, 5, 8, 9, 14, 15,
                2, 3, 6, 7, 10, 11, 12, 13, 0, 1, 4, 5, 8, 9, 14, 15,
                0, 1, 2, 3, 6, 7, 10, 11, 12, 13, 4, 5, 8, 9, 14, 15,
                4, 5, 6, 7, 10, 11, 12, 13, 0, 1, 2, 3, 8, 9, 14, 15,
                0, 1, 4, 5, 6, 7, 10, 11, 12, 13, 2, 3, 8, 9, 14, 15,
                2, 3, 4, 5, 6, 7, 10, 11, 12, 13, 0, 1, 8, 9, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 10, 11, 12, 13, 8, 9, 14, 15,
                8, 9, 10, 11, 12, 13, 0, 1, 2, 3, 4, 5, 6, 7, 14, 15,
                0, 1, 8, 9, 10, 11, 12, 13, 2, 3, 4, 5, 6, 7, 14, 15,
                2, 3, 8, 9, 10, 11, 12, 13, 0, 1, 4, 5, 6, 7, 14, 15,
                0, 1, 2, 3, 8, 9, 10, 11, 12, 13, 4, 5, 6, 7, 14, 15,
                4, 5, 8, 9, 10, 11, 12, 13, 0, 1, 2, 3, 6, 7, 14, 15,
                0, 1, 4, 5, 8, 9, 10, 11, 12, 13, 2, 3, 6, 7, 14, 15,
                2, 3, 4, 5, 8, 9, 10, 11, 12, 13, 0, 1, 6, 7, 14, 15,
                0, 1, 2, 3, 4, 5, 8, 9, 10, 11, 12, 13, 6, 7, 14, 15,
                6, 7, 8, 9, 10, 11, 12, 13, 0, 1, 2, 3, 4, 5, 14, 15,
                0, 1, 6, 7, 8, 9, 10, 11, 12, 13, 2, 3, 4, 5, 14, 15,
                2, 3, 6, 7, 8, 9, 10, 11, 12, 13, 0, 1, 4, 5, 14, 15,
                0, 1, 2, 3, 6, 7, 8, 9, 10, 11, 12, 13, 4, 5, 14, 15,
                4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 0, 1, 2, 3, 14, 15,
                0, 1, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 2, 3, 14, 15,
                2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 0, 1, 14, 15,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
                14, 15, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13,
                0, 1, 14, 15, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13,
                2, 3, 14, 15, 0, 1, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13,
                0, 1, 2, 3, 14, 15, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13,
                4, 5, 14, 15, 0, 1, 2, 3, 6, 7, 8, 9, 10, 11, 12, 13,
                0, 1, 4, 5, 14, 15, 2, 3, 6, 7, 8, 9, 10, 11, 12, 13,
                2, 3, 4, 5, 14, 15, 0, 1, 6, 7, 8, 9, 10, 11, 12, 13,
                0, 1, 2, 3, 4, 5, 14, 15, 6, 7, 8, 9, 10, 11, 12, 13,
                6, 7, 14, 15, 0, 1, 2, 3, 4, 5, 8, 9, 10, 11, 12, 13,
                0, 1, 6, 7, 14, 15, 2, 3, 4, 5, 8, 9, 10, 11, 12, 13,
                2, 3, 6, 7, 14, 15, 0, 1, 4, 5, 8, 9, 10, 11, 12, 13,
                0, 1, 2, 3, 6, 7, 14, 15, 4, 5, 8, 9, 10, 11, 12, 13,
                4, 5, 6, 7, 14, 15, 0, 1, 2, 3, 8, 9, 10, 11, 12, 13,
                0, 1, 4, 5, 6, 7, 14, 15, 2, 3, 8, 9, 10, 11, 12, 13,
                2, 3, 4, 5, 6, 7, 14, 15, 0, 1, 8, 9, 10, 11, 12, 13,
                0, 1, 2, 3, 4, 5, 6, 7, 14, 15, 8, 9, 10, 11, 12, 13,
                8, 9, 14, 15, 0, 1, 2, 3, 4, 5, 6, 7, 10, 11, 12, 13,
                0, 1, 8, 9, 14, 15, 2, 3, 4, 5, 6, 7, 10, 11, 12, 13,
                2, 3, 8, 9, 14, 15, 0, 1, 4, 5, 6, 7, 10, 11, 12, 13,
                0, 1, 2, 3, 8, 9, 14, 15, 4, 5, 6, 7, 10, 11, 12, 13,
                4, 5, 8, 9, 14, 15, 0, 1, 2, 3, 6, 7, 10, 11, 12, 13,
                0, 1, 4, 5, 8, 9, 14, 15, 2, 3, 6, 7, 10, 11, 12, 13,
                2, 3, 4, 5, 8, 9, 14, 15, 0, 1, 6, 7, 10, 11, 12, 13,
                0, 1, 2, 3, 4, 5, 8, 9, 14, 15, 6, 7, 10, 11, 12, 13,
                6, 7, 8, 9, 14, 15, 0, 1, 2, 3, 4, 5, 10, 11, 12, 13,
                0, 1, 6, 7, 8, 9, 14, 15, 2, 3, 4, 5, 10, 11, 12, 13,
                2, 3, 6, 7, 8, 9, 14, 15, 0, 1, 4, 5, 10, 11, 12, 13,
                0, 1, 2, 3, 6, 7, 8, 9, 14, 15, 4, 5, 10, 11, 12, 13,
                4, 5, 6, 7, 8, 9, 14, 15, 0, 1, 2, 3, 10, 11, 12, 13,
                0, 1, 4, 5, 6, 7, 8, 9, 14, 15, 2, 3, 10, 11, 12, 13,
                2, 3, 4, 5, 6, 7, 8, 9, 14, 15, 0, 1, 10, 11, 12, 13,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 14, 15, 10, 11, 12, 13,
                10, 11, 14, 15, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 12, 13,
                0, 1, 10, 11, 14, 15, 2, 3, 4, 5, 6, 7, 8, 9, 12, 13,
                2, 3, 10, 11, 14, 15, 0, 1, 4, 5, 6, 7, 8, 9, 12, 13,
                0, 1, 2, 3, 10, 11, 14, 15, 4, 5, 6, 7, 8, 9, 12, 13,
                4, 5, 10, 11, 14, 15, 0, 1, 2, 3, 6, 7, 8, 9, 12, 13,
                0, 1, 4, 5, 10, 11, 14, 15, 2, 3, 6, 7, 8, 9, 12, 13,
                2, 3, 4, 5, 10, 11, 14, 15, 0, 1, 6, 7, 8, 9, 12, 13,
                0, 1, 2, 3, 4, 5, 10, 11, 14, 15, 6, 7, 8, 9, 12, 13,
                6, 7, 10, 11, 14, 15, 0, 1, 2, 3, 4, 5, 8, 9, 12, 13,
                0, 1, 6, 7, 10, 11, 14, 15, 2, 3, 4, 5, 8, 9, 12, 13,
                2, 3, 6, 7, 10, 11, 14, 15, 0, 1, 4, 5, 8, 9, 12, 13,
                0, 1, 2, 3, 6, 7, 10, 11, 14, 15, 4, 5, 8, 9, 12, 13,
                4, 5, 6, 7, 10, 11, 14, 15, 0, 1, 2, 3, 8, 9, 12, 13,
                0, 1, 4, 5, 6, 7, 10, 11, 14, 15, 2, 3, 8, 9, 12, 13,
                2, 3, 4, 5, 6, 7, 10, 11, 14, 15, 0, 1, 8, 9, 12, 13,
                0, 1, 2, 3, 4, 5, 6, 7, 10, 11, 14, 15, 8, 9, 12, 13,
                8, 9, 10, 11, 14, 15, 0, 1, 2, 3, 4, 5, 6, 7, 12, 13,
                0, 1, 8, 9, 10, 11, 14, 15, 2, 3, 4, 5, 6, 7, 12, 13,
                2, 3, 8, 9, 10, 11, 14, 15, 0, 1, 4, 5, 6, 7, 12, 13,
                0, 1, 2, 3, 8, 9, 10, 11, 14, 15, 4, 5, 6, 7, 12, 13,
                4, 5, 8, 9, 10, 11, 14, 15, 0, 1, 2, 3, 6, 7, 12, 13,
                0, 1, 4, 5, 8, 9, 10, 11, 14, 15, 2, 3, 6, 7, 12, 13,
                2, 3, 4, 5, 8, 9, 10, 11, 14, 15, 0, 1, 6, 7, 12, 13,
                0, 1, 2, 3, 4, 5, 8, 9, 10, 11, 14, 15, 6, 7, 12, 13,
                6, 7, 8, 9, 10, 11, 14, 15, 0, 1, 2, 3, 4, 5, 12, 13,
                0, 1, 6, 7, 8, 9, 10, 11, 14, 15, 2, 3, 4, 5, 12, 13,
                2, 3, 6, 7, 8, 9, 10, 11, 14, 15, 0, 1, 4, 5, 12, 13,
                0, 1, 2, 3, 6, 7, 8, 9, 10, 11, 14, 15, 4, 5, 12, 13,
                4, 5, 6, 7, 8, 9, 10, 11, 14, 15, 0, 1, 2, 3, 12, 13,
                0, 1, 4, 5, 6, 7, 8, 9, 10, 11, 14, 15, 2, 3, 12, 13,
                2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 14, 15, 0, 1, 12, 13,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 14, 15, 12, 13,
                12, 13, 14, 15, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11,
                0, 1, 12, 13, 14, 15, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11,
                2, 3, 12, 13, 14, 15, 0, 1, 4, 5, 6, 7, 8, 9, 10, 11,
                0, 1, 2, 3, 12, 13, 14, 15, 4, 5, 6, 7, 8, 9, 10, 11,
                4, 5, 12, 13, 14, 15, 0, 1, 2, 3, 6, 7, 8, 9, 10, 11,
                0, 1, 4, 5, 12, 13, 14, 15, 2, 3, 6, 7, 8, 9, 10, 11,
                2, 3, 4, 5, 12, 13, 14, 15, 0, 1, 6, 7, 8, 9, 10, 11,
                0, 1, 2, 3, 4, 5, 12, 13, 14, 15, 6, 7, 8, 9, 10, 11,
                6, 7, 12, 13, 14, 15, 0, 1, 2, 3, 4, 5, 8, 9, 10, 11,
                0, 1, 6, 7, 12, 13, 14, 15, 2, 3, 4, 5, 8, 9, 10, 11,
                2, 3, 6, 7, 12, 13, 14, 15, 0, 1, 4, 5, 8, 9, 10, 11,
                0, 1, 2, 3, 6, 7, 12, 13, 14, 15, 4, 5, 8, 9, 10, 11,
                4, 5, 6, 7, 12, 13, 14, 15, 0, 1, 2, 3, 8, 9, 10, 11,
                0, 1, 4, 5, 6, 7, 12, 13, 14, 15, 2, 3, 8, 9, 10, 11,
                2, 3, 4, 5, 6, 7, 12, 13, 14, 15, 0, 1, 8, 9, 10, 11,
                0, 1, 2, 3, 4, 5, 6, 7, 12, 13, 14, 15, 8, 9, 10, 11,
                8, 9, 12, 13, 14, 15, 0, 1, 2, 3, 4, 5, 6, 7, 10, 11,
                0, 1, 8, 9, 12, 13, 14, 15, 2, 3, 4, 5, 6, 7, 10, 11,
                2, 3, 8, 9, 12, 13, 14, 15, 0, 1, 4, 5, 6, 7, 10, 11,
                0, 1, 2, 3, 8, 9, 12, 13, 14, 15, 4, 5, 6, 7, 10, 11,
                4, 5, 8, 9, 12, 13, 14, 15, 0, 1, 2, 3, 6, 7, 10, 11,
                0, 1, 4, 5, 8, 9, 12, 13, 14, 15, 2, 3, 6, 7, 10, 11,
                2, 3, 4, 5, 8, 9, 12, 13, 14, 15, 0, 1, 6, 7, 10, 11,
                0, 1, 2, 3, 4, 5, 8, 9, 12, 13, 14, 15, 6, 7, 10, 11,
                6, 7, 8, 9, 12, 13, 14, 15, 0, 1, 2, 3, 4, 5, 10, 11,
                0, 1, 6, 7, 8, 9, 12, 13, 14, 15, 2, 3, 4, 5, 10, 11,
                2, 3, 6, 7, 8, 9, 12, 13, 14, 15, 0, 1, 4, 5, 10, 11,
                0, 1, 2, 3, 6, 7, 8, 9, 12, 13, 14, 15, 4, 5, 10, 11,
                4, 5, 6, 7, 8, 9, 12, 13, 14, 15, 0, 1, 2, 3, 10, 11,
                0, 1, 4, 5, 6, 7, 8, 9, 12, 13, 14, 15, 2, 3, 10, 11,
                2, 3, 4, 5, 6, 7, 8, 9, 12, 13, 14, 15, 0, 1, 10, 11,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 12, 13, 14, 15, 10, 11,
                10, 11, 12, 13, 14, 15, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9,
                0, 1, 10, 11, 12, 13, 14, 15, 2, 3, 4, 5, 6, 7, 8, 9,
                2, 3, 10, 11, 12, 13, 14, 15, 0, 1, 4, 5, 6, 7, 8, 9,
                0, 1, 2, 3, 10, 11, 12, 13, 14, 15, 4, 5, 6, 7, 8, 9,
                4, 5, 10, 11, 12, 13, 14, 15, 0, 1, 2, 3, 6, 7, 8, 9,
                0, 1, 4, 5, 10, 11, 12, 13, 14, 15, 2, 3, 6, 7, 8, 9,
                2, 3, 4, 5, 10, 11, 12, 13, 14, 15, 0, 1, 6, 7, 8, 9,
                0, 1, 2, 3, 4, 5, 10, 11, 12, 13, 14, 15, 6, 7, 8, 9,
                6, 7, 10, 11, 12, 13, 14, 15, 0, 1, 2, 3, 4, 5, 8, 9,
                0, 1, 6, 7, 10, 11, 12, 13, 14, 15, 2, 3, 4, 5, 8, 9,
                2, 3, 6, 7, 10, 11, 12, 13, 14, 15, 0, 1, 4, 5, 8, 9,
                0, 1, 2, 3, 6, 7, 10, 11, 12, 13, 14, 15, 4, 5, 8, 9,
                4, 5, 6, 7, 10, 11, 12, 13, 14, 15, 0, 1, 2, 3, 8, 9,
                0, 1, 4, 5, 6, 7, 10, 11, 12, 13, 14, 15, 2, 3, 8, 9,
                2, 3, 4, 5, 6, 7, 10, 11, 12, 13, 14, 15, 0, 1, 8, 9,
                0, 1, 2, 3, 4, 5, 6, 7, 10, 11, 12, 13, 14, 15, 8, 9,
                8, 9, 10, 11, 12, 13, 14, 15, 0, 1, 2, 3, 4, 5, 6, 7,
                0, 1, 8, 9, 10, 11, 12, 13, 14, 15, 2, 3, 4, 5, 6, 7,
                2, 3, 8, 9, 10, 11, 12, 13, 14, 15, 0, 1, 4, 5, 6, 7,
                0, 1, 2, 3, 8, 9, 10, 11, 12, 13, 14, 15, 4, 5, 6, 7,
                4, 5, 8, 9, 10, 11, 12, 13, 14, 15, 0, 1, 2, 3, 6, 7,
                0, 1, 4, 5, 8, 9, 10, 11, 12, 13, 14, 15, 2, 3, 6, 7,
                2, 3, 4, 5, 8, 9, 10, 11, 12, 13, 14, 15, 0, 1, 6, 7,
                0, 1, 2, 3, 4, 5, 8, 9, 10, 11, 12, 13, 14, 15, 6, 7,
                6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 0, 1, 2, 3, 4, 5,
                0, 1, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 2, 3, 4, 5,
                2, 3, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 0, 1, 4, 5,
                0, 1, 2, 3, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 4, 5,
                4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 0, 1, 2, 3,
                0, 1, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 2, 3,
                2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 0, 1,
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15
            ];
    }
}
