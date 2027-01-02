// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Unicode;

namespace System
{
    // The text of a value whose type the caller's generic argument names, as UTF-16 or UTF-8. A program pays for the types it writes.
    internal static unsafe partial class ValueText
    {
        internal static bool TryWrite<T, TChar>(T value, Span<TChar> destination, out int written)
        {
            if (typeof(T) == typeof(bool)) return TryWriteText(Unsafe.BitCast<T, bool>(value) ? "True" : "False", destination, out written);
            if (typeof(T) == typeof(char)) return TryWriteText(new ReadOnlySpan<char>(&value, 1), destination, out written);
            if (typeof(T) == typeof(string)) return TryWriteText(Unsafe.As<T, string>(ref value), destination, out written);
            if (typeof(T) == typeof(StringBuilder)) return TryWriteText(TextOf(Unsafe.As<T, StringBuilder>(ref value)), destination, out written);
            if (typeof(T) == typeof(double)) return Number.TryWriteFloating(Unsafe.BitCast<T, double>(value), destination, out written);
            if (typeof(T) == typeof(float)) return Number.TryWriteFloating(Unsafe.BitCast<T, float>(value), destination, out written);
            return TryWriteOwn(value, destination, out written);
        }

        private static bool TryWriteInteger<T, TChar>(T value, Span<TChar> destination, out int written)
        {
            RequireInteger<T>();
            var bits = ReadBits(value, out var negative);
            return Number.TryWriteDecimal(negative ? 0 - bits : bits, negative, 1, destination, out written);
        }

        internal static bool TryWrite<T, TChar>(T value, Span<TChar> destination, out int written, ReadOnlySpan<char> format)
        {
            if (typeof(T) == typeof(bool)) return TryWriteText(Unsafe.BitCast<T, bool>(value) ? "True" : "False", destination, out written);
            if (typeof(T) == typeof(char)) return TryWriteText(new ReadOnlySpan<char>(&value, 1), destination, out written);
            if (typeof(T) == typeof(string)) return TryWriteText(Unsafe.As<T, string>(ref value), destination, out written);
            if (typeof(T) == typeof(StringBuilder)) return TryWriteText(TextOf(Unsafe.As<T, StringBuilder>(ref value)), destination, out written);
            if (typeof(T) == typeof(double)) return Number.TryFormatFloating(Unsafe.BitCast<T, double>(value), format, destination, out written);
            if (typeof(T) == typeof(float)) return Number.TryFormatFloating(Unsafe.BitCast<T, float>(value), format, destination, out written);
            return TryWriteOwn(value, destination, out written, format);
        }

        private static bool TryWriteInteger<T, TChar>(T value, Span<TChar> destination, out int written, ReadOnlySpan<char> format)
        {
            RequireInteger<T>();
            var bits = ReadBits(value, out var negative);
            return Number.TryFormat(negative ? 0 - bits : bits, negative, bits & ulong.MaxValue >> 64 - 8 * sizeof(T), format, destination,
                out written);
        }

        private static ReadOnlySpan<char> TextOf(StringBuilder builder) => builder == null ? default : builder.Characters;

        private static void RequireInteger<T>()
        {
            if (typeof(T) == typeof(int) || typeof(T) == typeof(uint) || typeof(T) == typeof(long) || typeof(T) == typeof(ulong)) return;
            if (typeof(T) == typeof(short) || typeof(T) == typeof(ushort) || typeof(T) == typeof(sbyte) || typeof(T) == typeof(byte)) return;
            if (typeof(T) == typeof(nint) || typeof(T) == typeof(nuint)) return;
            NetWasm.Unsupported.ValueText();
        }

        // The integer extended to 64 bits, with its sign.
        private static ulong ReadBits<T>(T value, out bool negative)
        {
            long bits = typeof(T) == typeof(int) ? Unsafe.BitCast<T, int>(value)
                : typeof(T) == typeof(uint) ? Unsafe.BitCast<T, uint>(value)
                : typeof(T) == typeof(short) ? Unsafe.BitCast<T, short>(value)
                : typeof(T) == typeof(ushort) ? Unsafe.BitCast<T, ushort>(value)
                : typeof(T) == typeof(sbyte) ? Unsafe.BitCast<T, sbyte>(value)
                : typeof(T) == typeof(byte) ? Unsafe.BitCast<T, byte>(value)
                : typeof(T) == typeof(nint) ? Unsafe.BitCast<T, nint>(value)
                : typeof(T) == typeof(nuint) ? (long)Unsafe.BitCast<T, nuint>(value)
                : Unsafe.BitCast<T, long>(value);
            negative = bits < 0 && typeof(T) != typeof(ulong) && typeof(T) != typeof(nuint);
            return unchecked((ulong)bits);
        }

        internal static bool TryWriteText<TChar>(ReadOnlySpan<char> text, Span<TChar> destination, out int written)
        {
            written = 0;
            if (sizeof(TChar) == sizeof(char))
            {
                if (text.Length > destination.Length) return false;
                for (; written < text.Length; written++) destination[written] = Number.Character<TChar>(text[written]);
                return true;
            }
            if (Utf8.FromUtf16(text, MemoryMarshal.CreateSpan(ref Unsafe.As<TChar, byte>(ref MemoryMarshal.GetReference(destination)), destination.Length),
                out _, out int length) != OperationStatus.Done) return false;
            written = length;
            return true;
        }
    }
}
