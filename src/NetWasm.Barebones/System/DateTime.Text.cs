// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;

namespace System
{
    // The text that no culture changes, and that of .NET's invariant culture. The methods without a format cost less, and a provider
    // changes nothing.
    public readonly partial struct DateTime : IComparable<DateTime>, IEquatable<DateTime>
    {
        public bool TryFormat(Span<char> destination, out int charsWritten) =>
            DateTimeFormat.TryFormatInvariantG(this, new TimeSpan(DateTimeFormat.NullOffset), destination, out charsWritten);
        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider provider = null) =>
            DateTimeFormat.TryFormat(this, new TimeSpan(DateTimeFormat.NullOffset), destination, out charsWritten, format);

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            DateTimeFormat.TryFormatInvariantG(this, new TimeSpan(DateTimeFormat.NullOffset), utf8Destination, out bytesWritten);
        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider provider = null) =>
            DateTimeFormat.TryFormat(this, new TimeSpan(DateTimeFormat.NullOffset), utf8Destination, out bytesWritten, format);

        public static DateTime Parse(ReadOnlySpan<char> s, IFormatProvider provider = null, DateTimeStyles styles = DateTimeStyles.None)
        {
            if (!TryParse(s, provider, styles, out DateTime result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, out DateTime result) => TryParse(s, null, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out DateTime result) => TryParse(s, provider, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, DateTimeStyles styles, out DateTime result) =>
            DateTimeParse.TryParse(s, styles, out result);
    }
}
