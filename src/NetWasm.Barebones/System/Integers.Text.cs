// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;

namespace System
{
    public interface IFormatProvider { }

    // The text of the integers, which .NET declares on each of them. The methods without a format cost less, and a provider
    // changes nothing: there are no cultures.
    public partial struct SByte
    {
        public readonly bool TryFormat(Span<char> destination, out int charsWritten) =>
            Number.TryWriteDecimal(Number.Magnitude(this), this < 0, 1, destination, out charsWritten);
        public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat(Number.Magnitude(this), this < 0, unchecked((byte)this), format, destination, out charsWritten);

        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            Number.TryWriteDecimal(Number.Magnitude(this), this < 0, 1, utf8Destination, out bytesWritten);
        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat(Number.Magnitude(this), this < 0, unchecked((byte)this), format, utf8Destination, out bytesWritten);

        public static sbyte Parse(ReadOnlySpan<char> s) => Parse(s, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<char> s, out sbyte result) => TryParse(s, NumberStyles.Integer, null, out result);

        public static sbyte Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out sbyte result)
        {
            var valid = Number.TryParse(s, style, (ulong)MaxValue, (ulong)MaxValue + 1, byte.MaxValue, out var bits);
            result = unchecked((sbyte)bits);
            return valid;
        }

        public static sbyte Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out sbyte result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);

        public static sbyte Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out sbyte result)
        {
            var valid = Number.TryParse(utf8Text, style, (ulong)MaxValue, (ulong)MaxValue + 1, byte.MaxValue, out var bits);
            result = unchecked((sbyte)bits);
            return valid;
        }
    }

    public partial struct Byte
    {
        public readonly bool TryFormat(Span<char> destination, out int charsWritten) =>
            Number.TryWriteDecimal((uint)this, false, 1, destination, out charsWritten);
        public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat((uint)this, false, this, format, destination, out charsWritten);

        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            Number.TryWriteDecimal((uint)this, false, 1, utf8Destination, out bytesWritten);
        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat((uint)this, false, this, format, utf8Destination, out bytesWritten);

        public static byte Parse(ReadOnlySpan<char> s) => Parse(s, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<char> s, out byte result) => TryParse(s, NumberStyles.Integer, null, out result);

        public static byte Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out byte result)
        {
            var valid = Number.TryParse(s, style, (ulong)MaxValue, 0, byte.MaxValue, out var bits);
            result = unchecked((byte)bits);
            return valid;
        }

        public static byte Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out byte result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);

        public static byte Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out byte result)
        {
            var valid = Number.TryParse(utf8Text, style, (ulong)MaxValue, 0, byte.MaxValue, out var bits);
            result = unchecked((byte)bits);
            return valid;
        }
    }

    public partial struct Int16
    {
        public readonly bool TryFormat(Span<char> destination, out int charsWritten) =>
            Number.TryWriteDecimal(Number.Magnitude(this), this < 0, 1, destination, out charsWritten);
        public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat(Number.Magnitude(this), this < 0, unchecked((ushort)this), format, destination, out charsWritten);

        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            Number.TryWriteDecimal(Number.Magnitude(this), this < 0, 1, utf8Destination, out bytesWritten);
        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat(Number.Magnitude(this), this < 0, unchecked((ushort)this), format, utf8Destination, out bytesWritten);

        public static short Parse(ReadOnlySpan<char> s) => Parse(s, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<char> s, out short result) => TryParse(s, NumberStyles.Integer, null, out result);

        public static short Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out short result)
        {
            var valid = Number.TryParse(s, style, (ulong)MaxValue, (ulong)MaxValue + 1, ushort.MaxValue, out var bits);
            result = unchecked((short)bits);
            return valid;
        }

        public static short Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out short result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);

        public static short Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out short result)
        {
            var valid = Number.TryParse(utf8Text, style, (ulong)MaxValue, (ulong)MaxValue + 1, ushort.MaxValue, out var bits);
            result = unchecked((short)bits);
            return valid;
        }
    }

    public partial struct UInt16
    {
        public readonly bool TryFormat(Span<char> destination, out int charsWritten) =>
            Number.TryWriteDecimal((uint)this, false, 1, destination, out charsWritten);
        public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat((uint)this, false, this, format, destination, out charsWritten);

        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            Number.TryWriteDecimal((uint)this, false, 1, utf8Destination, out bytesWritten);
        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat((uint)this, false, this, format, utf8Destination, out bytesWritten);

        public static ushort Parse(ReadOnlySpan<char> s) => Parse(s, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<char> s, out ushort result) => TryParse(s, NumberStyles.Integer, null, out result);

        public static ushort Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out ushort result)
        {
            var valid = Number.TryParse(s, style, (ulong)MaxValue, 0, ushort.MaxValue, out var bits);
            result = unchecked((ushort)bits);
            return valid;
        }

        public static ushort Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out ushort result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);

        public static ushort Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out ushort result)
        {
            var valid = Number.TryParse(utf8Text, style, (ulong)MaxValue, 0, ushort.MaxValue, out var bits);
            result = unchecked((ushort)bits);
            return valid;
        }
    }

    public partial struct Int32
    {
        public readonly bool TryFormat(Span<char> destination, out int charsWritten) =>
            Number.TryWriteDecimal(Number.Magnitude(this), this < 0, 1, destination, out charsWritten);
        public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat(Number.Magnitude(this), this < 0, unchecked((uint)this), format, destination, out charsWritten);

        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            Number.TryWriteDecimal(Number.Magnitude(this), this < 0, 1, utf8Destination, out bytesWritten);
        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat(Number.Magnitude(this), this < 0, unchecked((uint)this), format, utf8Destination, out bytesWritten);

        public static int Parse(ReadOnlySpan<char> s) => Parse(s, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<char> s, out int result) => TryParse(s, NumberStyles.Integer, null, out result);

        public static int Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out int result)
        {
            var valid = Number.TryParse(s, style, (ulong)MaxValue, (ulong)MaxValue + 1, uint.MaxValue, out var bits);
            result = unchecked((int)bits);
            return valid;
        }

        public static int Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out int result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);

        public static int Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out int result)
        {
            var valid = Number.TryParse(utf8Text, style, (ulong)MaxValue, (ulong)MaxValue + 1, uint.MaxValue, out var bits);
            result = unchecked((int)bits);
            return valid;
        }
    }

    public partial struct UInt32
    {
        public readonly bool TryFormat(Span<char> destination, out int charsWritten) =>
            Number.TryWriteDecimal((uint)this, false, 1, destination, out charsWritten);
        public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat((uint)this, false, this, format, destination, out charsWritten);

        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            Number.TryWriteDecimal((uint)this, false, 1, utf8Destination, out bytesWritten);
        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat((uint)this, false, this, format, utf8Destination, out bytesWritten);

        public static uint Parse(ReadOnlySpan<char> s) => Parse(s, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<char> s, out uint result) => TryParse(s, NumberStyles.Integer, null, out result);

        public static uint Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out uint result)
        {
            var valid = Number.TryParse(s, style, (ulong)MaxValue, 0, uint.MaxValue, out var bits);
            result = unchecked((uint)bits);
            return valid;
        }

        public static uint Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out uint result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);

        public static uint Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out uint result)
        {
            var valid = Number.TryParse(utf8Text, style, (ulong)MaxValue, 0, uint.MaxValue, out var bits);
            result = unchecked((uint)bits);
            return valid;
        }
    }

    public partial struct Int64
    {
        public readonly bool TryFormat(Span<char> destination, out int charsWritten) =>
            Number.TryWriteDecimal(Number.Magnitude(this), this < 0, 1, destination, out charsWritten);
        public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat(Number.Magnitude(this), this < 0, unchecked((ulong)this), format, destination, out charsWritten);

        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            Number.TryWriteDecimal(Number.Magnitude(this), this < 0, 1, utf8Destination, out bytesWritten);
        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat(Number.Magnitude(this), this < 0, unchecked((ulong)this), format, utf8Destination, out bytesWritten);

        public static long Parse(ReadOnlySpan<char> s) => Parse(s, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<char> s, out long result) => TryParse(s, NumberStyles.Integer, null, out result);

        public static long Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out long result)
        {
            var valid = Number.TryParse(s, style, (ulong)MaxValue, (ulong)MaxValue + 1, ulong.MaxValue, out var bits);
            result = unchecked((long)bits);
            return valid;
        }

        public static long Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out long result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);

        public static long Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out long result)
        {
            var valid = Number.TryParse(utf8Text, style, (ulong)MaxValue, (ulong)MaxValue + 1, ulong.MaxValue, out var bits);
            result = unchecked((long)bits);
            return valid;
        }
    }

    public partial struct UInt64
    {
        public readonly bool TryFormat(Span<char> destination, out int charsWritten) =>
            Number.TryWriteDecimal((ulong)this, false, 1, destination, out charsWritten);
        public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat((ulong)this, false, this, format, destination, out charsWritten);

        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            Number.TryWriteDecimal((ulong)this, false, 1, utf8Destination, out bytesWritten);
        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat((ulong)this, false, this, format, utf8Destination, out bytesWritten);

        public static ulong Parse(ReadOnlySpan<char> s) => Parse(s, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<char> s, out ulong result) => TryParse(s, NumberStyles.Integer, null, out result);

        public static ulong Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out ulong result)
        {
            var valid = Number.TryParse(s, style, (ulong)MaxValue, 0, ulong.MaxValue, out var bits);
            result = unchecked((ulong)bits);
            return valid;
        }

        public static ulong Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out ulong result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);

        public static ulong Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out ulong result)
        {
            var valid = Number.TryParse(utf8Text, style, (ulong)MaxValue, 0, ulong.MaxValue, out var bits);
            result = unchecked((ulong)bits);
            return valid;
        }
    }

    public partial struct IntPtr
    {
        public readonly bool TryFormat(Span<char> destination, out int charsWritten) =>
            Number.TryWriteDecimal(Number.Magnitude(this), this < 0, 1, destination, out charsWritten);
        public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat(Number.Magnitude(this), this < 0, unchecked((nuint)this), format, destination, out charsWritten);

        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            Number.TryWriteDecimal(Number.Magnitude(this), this < 0, 1, utf8Destination, out bytesWritten);
        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat(Number.Magnitude(this), this < 0, unchecked((nuint)this), format, utf8Destination, out bytesWritten);

        public static nint Parse(ReadOnlySpan<char> s) => Parse(s, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<char> s, out nint result) => TryParse(s, NumberStyles.Integer, null, out result);

        public static nint Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out nint result)
        {
            var valid = Number.TryParse(s, style, (ulong)MaxValue, (ulong)MaxValue + 1, nuint.MaxValue, out var bits);
            result = unchecked((nint)bits);
            return valid;
        }

        public static nint Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out nint result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);

        public static nint Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out nint result)
        {
            var valid = Number.TryParse(utf8Text, style, (ulong)MaxValue, (ulong)MaxValue + 1, nuint.MaxValue, out var bits);
            result = unchecked((nint)bits);
            return valid;
        }
    }

    public partial struct UIntPtr
    {
        public readonly bool TryFormat(Span<char> destination, out int charsWritten) =>
            Number.TryWriteDecimal((ulong)this, false, 1, destination, out charsWritten);
        public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat((ulong)this, false, this, format, destination, out charsWritten);

        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            Number.TryWriteDecimal((ulong)this, false, 1, utf8Destination, out bytesWritten);
        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormat((ulong)this, false, this, format, utf8Destination, out bytesWritten);

        public static nuint Parse(ReadOnlySpan<char> s) => Parse(s, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<char> s, out nuint result) => TryParse(s, NumberStyles.Integer, null, out result);

        public static nuint Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out nuint result)
        {
            var valid = Number.TryParse(s, style, (ulong)MaxValue, 0, nuint.MaxValue, out var bits);
            result = unchecked((nuint)bits);
            return valid;
        }

        public static nuint Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, NumberStyles.Integer);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out nuint result) => TryParse(utf8Text, NumberStyles.Integer, null, out result);

        public static nuint Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out var result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out nuint result)
        {
            var valid = Number.TryParse(utf8Text, style, (ulong)MaxValue, 0, nuint.MaxValue, out var bits);
            result = unchecked((nuint)bits);
            return valid;
        }
    }
}
