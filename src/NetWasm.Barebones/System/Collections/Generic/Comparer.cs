// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Collections.Generic
{
    public interface IComparer<in T> { int Compare(T x, T y); }

    // The order of a type. nwc turns `Comparer<T>.Default.Compare(x, y)` into a direct call of the class below that is T's, so no
    // comparer is ever an object.
    public abstract class Comparer<T> : IComparer<T>
    {
        public static Comparer<T> Default => NetWasm.Unsupported.OrderComparer<T>();

        public abstract int Compare(T x, T y);
    }

    internal sealed class GenericComparer<T> : Comparer<T> where T : IComparable<T>
    {
        public override int Compare(T x, T y) => x == null ? y == null ? 0 : -1 : y == null ? 1 : x.CompareTo(y);
    }

    internal sealed class NullableComparer<T> : Comparer<T?> where T : struct
    {
        public override int Compare(T? x, T? y) => x.HasValue && y.HasValue
            ? Comparer<T>.Default.Compare(x.GetValueOrDefault(), y.GetValueOrDefault())
            : x.HasValue ? 1 : y.HasValue ? -1 : 0;
    }

    // As its underlying type, whose test below is constant for each enum.
    internal sealed unsafe class EnumComparer<T> : Comparer<T> where T : struct
    {
        public override int Compare(T x, T y)
        {
            if (typeof(T).GetEnumUnderlyingType() == typeof(sbyte)) return Compare<sbyte>(x, y);
            if (typeof(T).GetEnumUnderlyingType() == typeof(byte)) return Compare<byte>(x, y);
            if (typeof(T).GetEnumUnderlyingType() == typeof(short)) return Compare<short>(x, y);
            if (typeof(T).GetEnumUnderlyingType() == typeof(ushort)) return Compare<ushort>(x, y);
            if (typeof(T).GetEnumUnderlyingType() == typeof(int)) return Compare<int>(x, y);
            if (typeof(T).GetEnumUnderlyingType() == typeof(uint)) return Compare<uint>(x, y);
            if (typeof(T).GetEnumUnderlyingType() == typeof(long)) return Compare<long>(x, y);
            return Compare<ulong>(x, y);
        }

        private static int Compare<TNumber>(T x, T y) => Comparer<TNumber>.Default.Compare(*(TNumber*)&x, *(TNumber*)&y);
    }

    internal sealed class ObjectComparer<T> : Comparer<T>
    {
        public override int Compare(T x, T y) => NetWasm.Unsupported.Order();
    }
}
