// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Cut down from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Runtime/Intrinsics/Vector128_1.cs
// NetWasm: the operations on WebAssembly's 128 bits. nwc implements those that call themselves, one or a few instructions each.

using System.Runtime.CompilerServices;

namespace System.Runtime.Intrinsics
{
    [Intrinsic]
    public readonly unsafe struct Vector128<T> : IEquatable<Vector128<T>>
    {
        // nwc keeps a vector in one 128-bit value, and nothing reads these fields. They are its size.
#pragma warning disable CS0169
        private readonly ulong _lower;
        private readonly ulong _upper;
#pragma warning restore CS0169

        public static Vector128<T> Zero => default;

        public static Vector128<T> AllBitsSet => Vector128.Create(-1).As<int, T>();

        public static Vector128<T> One
        {
            get
            {
                if (typeof(T) == typeof(float)) return Vector128.Create(1f).As<float, T>();
                if (typeof(T) == typeof(double)) return Vector128.Create(1d).As<double, T>();
                if (sizeof(T) == 1) return Vector128.Create((byte)1).As<byte, T>();
                if (sizeof(T) == 2) return Vector128.Create((short)1).As<short, T>();
                if (sizeof(T) == 4) return Vector128.Create(1).As<int, T>();
                return Vector128.Create(1L).As<long, T>();
            }
        }

        public static Vector128<T> Indices
        {
            get
            {
                if (typeof(T) == typeof(float)) return Vector128.Create(0f, 1, 2, 3).As<float, T>();
                if (typeof(T) == typeof(double)) return Vector128.Create(0d, 1).As<double, T>();
                if (sizeof(T) == 1) return Vector128.Create((byte)0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15).As<byte, T>();
                if (sizeof(T) == 2) return Vector128.Create((short)0, 1, 2, 3, 4, 5, 6, 7).As<short, T>();
                if (sizeof(T) == 4) return Vector128.Create(0, 1, 2, 3).As<int, T>();
                return Vector128.Create(0L, 1).As<long, T>();
            }
        }

        public static int Count => 16 / sizeof(T);

        public static bool IsSupported =>
            typeof(T) == typeof(byte) || typeof(T) == typeof(sbyte) || typeof(T) == typeof(short) || typeof(T) == typeof(ushort) ||
            typeof(T) == typeof(int) || typeof(T) == typeof(uint) || typeof(T) == typeof(long) || typeof(T) == typeof(ulong) ||
            typeof(T) == typeof(nint) || typeof(T) == typeof(nuint) || typeof(T) == typeof(float) || typeof(T) == typeof(double);

        public T this[int index] { [Intrinsic] get => this[index]; }

        [Intrinsic] public static Vector128<T> operator +(Vector128<T> left, Vector128<T> right) => left + right;
        [Intrinsic] public static Vector128<T> operator -(Vector128<T> left, Vector128<T> right) => left - right;
        [Intrinsic] public static Vector128<T> operator *(Vector128<T> left, Vector128<T> right) => left * right;
        [Intrinsic] public static Vector128<T> operator /(Vector128<T> left, Vector128<T> right) => left / right;
        [Intrinsic] public static Vector128<T> operator &(Vector128<T> left, Vector128<T> right) => left & right;
        [Intrinsic] public static Vector128<T> operator |(Vector128<T> left, Vector128<T> right) => left | right;
        [Intrinsic] public static Vector128<T> operator ^(Vector128<T> left, Vector128<T> right) => left ^ right;
        [Intrinsic] public static Vector128<T> operator *(Vector128<T> left, T right) => left * right;
        [Intrinsic] public static Vector128<T> operator *(T left, Vector128<T> right) => left * right;
        [Intrinsic] public static Vector128<T> operator /(Vector128<T> left, T right) => left / right;
        [Intrinsic] public static Vector128<T> operator ~(Vector128<T> vector) => ~vector;
        [Intrinsic] public static Vector128<T> operator -(Vector128<T> vector) => -vector;
        public static Vector128<T> operator +(Vector128<T> value) => value;
        [Intrinsic] public static Vector128<T> operator <<(Vector128<T> value, int shiftCount) => value << shiftCount;
        [Intrinsic] public static Vector128<T> operator >>(Vector128<T> value, int shiftCount) => value >> shiftCount;
        [Intrinsic] public static Vector128<T> operator >>>(Vector128<T> value, int shiftCount) => value >>> shiftCount;
        [Intrinsic] public static bool operator ==(Vector128<T> left, Vector128<T> right) => left == right;
        [Intrinsic] public static bool operator !=(Vector128<T> left, Vector128<T> right) => left != right;

        // As float and double compare, where what is not a number equals itself.
        public bool Equals(Vector128<T> other)
        {
            if (typeof(T) != typeof(float) && typeof(T) != typeof(double)) return this == other;
            var equal = Vector128.Equals(this, other) | ~(Vector128.Equals(this, this) | Vector128.Equals(other, other));
            return Vector128.AllWhereAllBitsSet(equal);
        }

        public override bool Equals(object obj) => obj is Vector128<T> other && Equals(other);

        public override int GetHashCode()
        {
            HashCode code = default;
            for (var lane = 0; lane < Count; lane++) code.Add(this[lane]);
            return code.ToHashCode();
        }
    }
}
