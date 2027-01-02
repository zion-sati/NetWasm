// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;

namespace System
{
    // The text that no culture changes, and that of .NET's invariant culture. The methods without a format cost less, and a provider
    // changes nothing.
    public readonly partial struct TimeSpan : IComparable<TimeSpan>, IEquatable<TimeSpan>
    {
        public bool TryFormat(Span<char> destination, out int charsWritten) =>
            TimeSpanFormat.TryFormatStandard(this, TimeSpanFormat.StandardFormat.C, default, destination, out charsWritten);
        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider formatProvider = null) =>
            TimeSpanFormat.TryFormat(this, destination, out charsWritten, format);

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            TimeSpanFormat.TryFormatStandard(this, TimeSpanFormat.StandardFormat.C, default, utf8Destination, out bytesWritten);
        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider formatProvider = null) =>
            TimeSpanFormat.TryFormat(this, utf8Destination, out bytesWritten, format);

        public static TimeSpan Parse(ReadOnlySpan<char> input, IFormatProvider formatProvider = null)
        {
            if (!TryParse(input, formatProvider, out TimeSpan result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> input, out TimeSpan result) => TryParse(input, null, out result);
        public static bool TryParse(ReadOnlySpan<char> input, IFormatProvider formatProvider, out TimeSpan result) => TimeSpanParse.TryParse(input, out result);
    }
}
