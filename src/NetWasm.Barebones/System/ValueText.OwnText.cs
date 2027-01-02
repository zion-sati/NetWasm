// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace System
{
    // The types that have TryFormat methods of their own. What is left is an integer.
    internal static unsafe partial class ValueText
    {
        private static bool TryWriteOwn<T, TChar>(T value, Span<TChar> destination, out int written)
        {
            if (typeof(T) == typeof(TimeSpan))
            {
                var own = Unsafe.BitCast<T, TimeSpan>(value);
                return typeof(TChar) == typeof(char)
                    ? own.TryFormat(As<TChar, char>(destination), out written)
                    : own.TryFormat(As<TChar, byte>(destination), out written);
            }
            if (typeof(T) == typeof(DateTime))
            {
                var own = Unsafe.BitCast<T, DateTime>(value);
                return typeof(TChar) == typeof(char)
                    ? own.TryFormat(As<TChar, char>(destination), out written)
                    : own.TryFormat(As<TChar, byte>(destination), out written);
            }
            if (typeof(T) == typeof(DateTimeOffset))
            {
                var own = Unsafe.BitCast<T, DateTimeOffset>(value);
                return typeof(TChar) == typeof(char)
                    ? own.TryFormat(As<TChar, char>(destination), out written)
                    : own.TryFormat(As<TChar, byte>(destination), out written);
            }
            if (typeof(T) == typeof(DateOnly))
            {
                var own = Unsafe.BitCast<T, DateOnly>(value);
                return typeof(TChar) == typeof(char)
                    ? own.TryFormat(As<TChar, char>(destination), out written)
                    : own.TryFormat(As<TChar, byte>(destination), out written);
            }
            if (typeof(T) == typeof(TimeOnly))
            {
                var own = Unsafe.BitCast<T, TimeOnly>(value);
                return typeof(TChar) == typeof(char)
                    ? own.TryFormat(As<TChar, char>(destination), out written)
                    : own.TryFormat(As<TChar, byte>(destination), out written);
            }
            if (typeof(T) == typeof(Guid))
            {
                var own = Unsafe.BitCast<T, Guid>(value);
                return typeof(TChar) == typeof(char)
                    ? own.TryFormat(As<TChar, char>(destination), out written)
                    : own.TryFormat(As<TChar, byte>(destination), out written);
            }
            if (typeof(T) == typeof(decimal)) return Number.TryWrite(Unsafe.BitCast<T, decimal>(value), destination, out written);
            return TryWriteInteger(value, destination, out written);
        }

        private static bool TryWriteOwn<T, TChar>(T value, Span<TChar> destination, out int written, ReadOnlySpan<char> format)
        {
            if (typeof(T) == typeof(TimeSpan))
            {
                var own = Unsafe.BitCast<T, TimeSpan>(value);
                return typeof(TChar) == typeof(char)
                    ? own.TryFormat(As<TChar, char>(destination), out written, format)
                    : own.TryFormat(As<TChar, byte>(destination), out written, format);
            }
            if (typeof(T) == typeof(DateTime))
            {
                var own = Unsafe.BitCast<T, DateTime>(value);
                return typeof(TChar) == typeof(char)
                    ? own.TryFormat(As<TChar, char>(destination), out written, format)
                    : own.TryFormat(As<TChar, byte>(destination), out written, format);
            }
            if (typeof(T) == typeof(DateTimeOffset))
            {
                var own = Unsafe.BitCast<T, DateTimeOffset>(value);
                return typeof(TChar) == typeof(char)
                    ? own.TryFormat(As<TChar, char>(destination), out written, format)
                    : own.TryFormat(As<TChar, byte>(destination), out written, format);
            }
            if (typeof(T) == typeof(DateOnly))
            {
                var own = Unsafe.BitCast<T, DateOnly>(value);
                return typeof(TChar) == typeof(char)
                    ? own.TryFormat(As<TChar, char>(destination), out written, format)
                    : own.TryFormat(As<TChar, byte>(destination), out written, format);
            }
            if (typeof(T) == typeof(TimeOnly))
            {
                var own = Unsafe.BitCast<T, TimeOnly>(value);
                return typeof(TChar) == typeof(char)
                    ? own.TryFormat(As<TChar, char>(destination), out written, format)
                    : own.TryFormat(As<TChar, byte>(destination), out written, format);
            }
            if (typeof(T) == typeof(Guid))
            {
                var own = Unsafe.BitCast<T, Guid>(value);
                return typeof(TChar) == typeof(char)
                    ? own.TryFormat(As<TChar, char>(destination), out written, format)
                    : own.TryFormat(As<TChar, byte>(destination), out written, format);
            }
            if (typeof(T) == typeof(decimal)) return Number.TryFormat(Unsafe.BitCast<T, decimal>(value), format, destination, out written);
            return TryWriteInteger(value, destination, out written, format);
        }

        private static Span<TTo> As<TFrom, TTo>(Span<TFrom> span) =>
            MemoryMarshal.CreateSpan(ref Unsafe.As<TFrom, TTo>(ref MemoryMarshal.GetReference(span)), span.Length);
    }
}
