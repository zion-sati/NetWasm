// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;

namespace System
{
    // The text of the floating-point numbers. The methods without a format cost less.
    public partial struct Double
    {
        public readonly bool TryFormat(Span<char> destination, out int charsWritten) =>
            Number.TryWriteFloating(this, destination, out charsWritten);
        public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormatFloating(this, format, destination, out charsWritten);

        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            Number.TryWriteFloating(this, utf8Destination, out bytesWritten);
        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormatFloating(this, format, utf8Destination, out bytesWritten);

        public static double Parse(ReadOnlySpan<char> s) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands);
        public static bool TryParse(ReadOnlySpan<char> s, out double result) =>
            TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);

        public static double Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out double result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out double result) =>
            Number.TryParse(s, style, out result);

        public static double Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out double result) =>
            TryParse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);

        public static double Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out double result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out double result) =>
            Number.TryParse(utf8Text, style, out result);
    }

    public partial struct Single
    {
        public readonly bool TryFormat(Span<char> destination, out int charsWritten) =>
            Number.TryWriteFloating(this, destination, out charsWritten);
        public readonly bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormatFloating(this, format, destination, out charsWritten);

        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            Number.TryWriteFloating(this, utf8Destination, out bytesWritten);
        public readonly bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format,
            IFormatProvider provider = null) =>
            Number.TryFormatFloating(this, format, utf8Destination, out bytesWritten);

        public static float Parse(ReadOnlySpan<char> s) => Parse(s, NumberStyles.Float | NumberStyles.AllowThousands);
        public static bool TryParse(ReadOnlySpan<char> s, out float result) =>
            TryParse(s, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);

        public static float Parse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out float result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out float result) =>
            Number.TryParse(s, style, out result);

        public static float Parse(ReadOnlySpan<byte> utf8Text) => Parse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out float result) =>
            TryParse(utf8Text, NumberStyles.Float | NumberStyles.AllowThousands, null, out result);

        public static float Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out float result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out float result) =>
            Number.TryParse(utf8Text, style, out result);
    }
}
