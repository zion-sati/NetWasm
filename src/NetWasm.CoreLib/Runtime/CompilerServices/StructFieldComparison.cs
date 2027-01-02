// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Diagnostics;

namespace System.Runtime.CompilerServices
{
    // What ValueType.Equals and GetHashCode do with a field whose struct type overrides Equals: the compiler, which writes
    // both for each struct, calls these with the fields' addresses. The method runs on a copy of the field, as .NET's runs on
    // a box of it, so one that changes its struct does not change the field. Hidden from stack traces, as the compiler's code is.
    internal static class StructFieldComparison
    {
        [StackTraceHidden]
        internal static bool FieldEquals<T>(ref T left, ref T right) where T : struct
        {
            T own = left;
            return own.Equals((object)right);
        }

        // A box of an empty nullable is null: two of them are equal, and the left value's method is asked about one on the
        // right, which Nullable<T>.Equals answers itself.
        [StackTraceHidden]
        internal static bool NullableFieldEquals<T>(ref T? left, ref T? right) where T : struct
        {
            if (!left.HasValue) return !right.HasValue;
            T own = left.GetValueOrDefault();
            return own.Equals((object?)right);
        }

        // The two for a struct of the core library, whose Equals(object) answers as its IEquatable<T> does (the compiler's
        // StructFieldMethodResolver): without a box, a program that compares a decimal has no decimal among its objects.
        [StackTraceHidden]
        internal static bool EquatableFieldEquals<T>(ref T left, ref T right) where T : struct, IEquatable<T>
        {
            T own = left;
            return own.Equals(right);
        }

        [StackTraceHidden]
        internal static bool NullableEquatableFieldEquals<T>(ref T? left, ref T? right) where T : struct, IEquatable<T>
        {
            if (!left.HasValue) return !right.HasValue;
            T own = left.GetValueOrDefault();
            return right.HasValue && own.Equals(right.GetValueOrDefault());
        }

        [StackTraceHidden]
        internal static bool InlineArrayEquals<T>(ref T left, ref T right) =>
            throw new NotSupportedException(global::System.SR.NotSupported_InlineArrayEqualsGetHashCode);

        [StackTraceHidden]
        internal static int InlineArrayHashCode<T>(ref T field) =>
            throw new NotSupportedException(global::System.SR.NotSupported_InlineArrayEqualsGetHashCode);

        // T may be a nullable, whose own method asks the value's.
        [StackTraceHidden]
        internal static int FieldHashCode<T>(ref T field)
        {
            T own = field;
            return own!.GetHashCode();
        }
    }
}
