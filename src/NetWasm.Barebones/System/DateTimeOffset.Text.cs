// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;

namespace System
{
    // The text that no culture changes, and that of .NET's invariant culture. The methods without a format cost less, and a provider
    // changes nothing.
    public readonly partial struct DateTimeOffset : IComparable<DateTimeOffset>, IEquatable<DateTimeOffset>
    {
        public bool TryFormat(Span<char> destination, out int charsWritten) =>
            DateTimeFormat.TryFormatInvariantG(ClockDateTime, Offset, destination, out charsWritten);
        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider formatProvider = null) =>
            DateTimeFormat.TryFormat(ClockDateTime, Offset, destination, out charsWritten, format);

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            DateTimeFormat.TryFormatInvariantG(ClockDateTime, Offset, utf8Destination, out bytesWritten);
        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider formatProvider = null) =>
            DateTimeFormat.TryFormat(ClockDateTime, Offset, utf8Destination, out bytesWritten, format);

        public static DateTimeOffset Parse(ReadOnlySpan<char> input, IFormatProvider formatProvider = null, DateTimeStyles styles = DateTimeStyles.None)
        {
            if (!TryParse(input, formatProvider, styles, out DateTimeOffset result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> input, out DateTimeOffset result) => TryParse(input, null, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> input, IFormatProvider formatProvider, out DateTimeOffset result) => TryParse(input, formatProvider, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> input, IFormatProvider formatProvider, DateTimeStyles styles, out DateTimeOffset result) =>
            DateTimeParse.TryParse(input, styles, out result);
    }
}
