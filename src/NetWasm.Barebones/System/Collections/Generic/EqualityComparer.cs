// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Collections.Generic
{
    public interface IEqualityComparer<in T>
    {
        bool Equals(T x, T y);
        int GetHashCode(T obj);
    }

    // How records and collections compare. nwc turns `EqualityComparer<T>.Default.Equals(x, y)` into a direct call of the class below
    // that is T's, so no comparer is ever an object.
    public abstract class EqualityComparer<T> : IEqualityComparer<T>
    {
        public static EqualityComparer<T> Default => NetWasm.Unsupported.Comparer<T>();

        public abstract bool Equals(T x, T y);

        public abstract int GetHashCode(T obj);
    }

    internal sealed class GenericEqualityComparer<T> : EqualityComparer<T> where T : IEquatable<T>
    {
        public override bool Equals(T x, T y) => x == null ? y == null : y != null && x.Equals(y);

        public override int GetHashCode(T obj) => obj == null ? 0 : obj.GetHashCode();
    }

    internal sealed class NullableEqualityComparer<T> : EqualityComparer<T?> where T : struct
    {
        public override bool Equals(T? x, T? y) => x.HasValue == y.HasValue &&
            (!x.HasValue || EqualityComparer<T>.Default.Equals(x.GetValueOrDefault(), y.GetValueOrDefault()));

        public override int GetHashCode(T? obj) => obj.HasValue ? EqualityComparer<T>.Default.GetHashCode(obj.GetValueOrDefault()) : 0;
    }

    internal sealed unsafe class EnumEqualityComparer<T> : EqualityComparer<T> where T : struct
    {
        public override bool Equals(T x, T y) => sizeof(T) switch
        {
            1 => *(byte*)&x == *(byte*)&y,
            2 => *(short*)&x == *(short*)&y,
            4 => *(int*)&x == *(int*)&y,
            _ => *(long*)&x == *(long*)&y,
        };

        // As its underlying type's.
        public override int GetHashCode(T obj)
        {
            if (typeof(T).GetEnumUnderlyingType() == typeof(sbyte)) return *(sbyte*)&obj;
            if (typeof(T).GetEnumUnderlyingType() == typeof(short)) return *(short*)&obj;
            return sizeof(T) switch
            {
                1 => *(byte*)&obj,
                2 => *(ushort*)&obj,
                4 => *(int*)&obj,
                _ => (*(long*)&obj).GetHashCode(),
            };
        }
    }

    internal sealed class StringEqualityComparer : EqualityComparer<string>
    {
        public override bool Equals(string x, string y) => string.Equals(x, y);

        public override int GetHashCode(string obj) => obj == null ? 0 : obj.GetHashCode();
    }

    internal sealed class ObjectEqualityComparer<T> : EqualityComparer<T>
    {
        public override bool Equals(T x, T y) => x == null ? y == null : y != null && x.Equals(y);

        // The type of a record is an address, and no object.
        public override unsafe int GetHashCode(T obj) =>
            typeof(T) == typeof(Type) ? (int)*(nint*)&obj : obj == null ? 0 : obj.GetHashCode();
    }
}
