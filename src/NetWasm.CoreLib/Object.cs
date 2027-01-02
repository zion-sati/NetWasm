// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;

namespace System
{
    [Serializable]
    [System.Runtime.CompilerServices.TypeForwardedFrom("mscorlib, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089")]
    public class Object
    {
        public Object()
        {
        }

        ~Object()
        {
        }

        public virtual bool Equals(object? obj) => this == obj;
        public virtual int GetHashCode() => ObjectIdentityRuntime.GetHashCode(this);
        public virtual string ToString() => GetType().ToString();
        // The compiler lowers every call to GetType, this one included, to a read of the object's
        // type; the body is what a delegate or function pointer to GetType runs.
        [Intrinsic]
        public Type GetType() => GetType();
        [Intrinsic]
        [Runtime.CompilerServices.MethodImpl(Runtime.CompilerServices.MethodImplOptions.InternalCall)]
        protected extern object MemberwiseClone();
        public static bool Equals(object? objA, object? objB)
        {
            if (objA == objB) return true;
            if (objA == null || objB == null) return false;
            return objA.Equals(objB);
        }
        // The first value's own Equals alone answers, for a null and for the same object too, where Equals above answers
        // itself. So ValueType.Equals compares a struct's reference fields, for which the compiler calls it by its name.
        internal static bool EqualsByFirst(object? first, object? second) =>
            first == null ? second == null : first.Equals(second);
        internal static int GetValueHashCode(object? value) =>
            value?.GetHashCode() ?? 0;
        public static bool ReferenceEquals(object? objA, object? objB) => objA == objB;
    }

    public interface IEquatable<T> where T : allows ref struct
    {
        bool Equals(T? other);
    }

    public interface IComparable
    {
        int CompareTo(object? obj);
    }

    public interface IComparable<in T> where T : allows ref struct
    {
        int CompareTo(T? other);
    }
}
