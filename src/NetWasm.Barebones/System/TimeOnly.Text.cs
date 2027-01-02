// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;

namespace System
{
    // The text that no culture changes, and that of .NET's invariant culture. The methods without a format cost less, and a provider
    // changes nothing.
    public readonly partial struct TimeOnly : IComparable<TimeOnly>, IEquatable<TimeOnly>
    {
        public bool TryFormat(Span<char> destination, out int charsWritten) =>
            DateTimeFormat.TryFormatTimeOnlyShort(this, destination, out charsWritten);
        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider provider = null) =>
            DateTimeFormat.TryFormat(this, destination, out charsWritten, format);

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            DateTimeFormat.TryFormatTimeOnlyShort(this, utf8Destination, out bytesWritten);
        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider provider = null) =>
            DateTimeFormat.TryFormat(this, utf8Destination, out bytesWritten, format);

        public static TimeOnly Parse(ReadOnlySpan<char> s, IFormatProvider provider = null, DateTimeStyles style = DateTimeStyles.None)
        {
            if (!TryParse(s, provider, style, out TimeOnly result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, out TimeOnly result) => TryParse(s, null, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out TimeOnly result) => TryParse(s, provider, DateTimeStyles.None, out result);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, DateTimeStyles style, out TimeOnly result)
        {
            DateTimeParse.ValidateWithoutZone(style);
            var reader = new IsoText(s);
            bool valid = reader.ReadTime() && reader.IsAtEnd;
            result = valid && reader.Ticks != TimeSpan.TicksPerDay ? new TimeOnly(reader.Ticks) : default;
            return valid;
        }
    }
}
