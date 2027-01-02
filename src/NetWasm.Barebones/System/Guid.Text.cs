// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    // Without a format the text is that of the format D, which costs less than a format does. A provider changes nothing.
    public readonly partial struct Guid : IComparable<Guid>, IEquatable<Guid>
    {
        public bool TryFormat(Span<char> destination, out int charsWritten) =>
            TryFormatCore(destination, out charsWritten, TryFormatFlags_UseDashes | 36);
        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) =>
            TryFormatCore(utf8Destination, out bytesWritten, TryFormatFlags_UseDashes | 36);

        public static Guid Parse(ReadOnlySpan<char> s, IFormatProvider provider) => Parse(s);
        public static Guid Parse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider) => Parse(utf8Text);
        public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider provider, out Guid result) => TryParse(s, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, IFormatProvider provider, out Guid result) => TryParse(utf8Text, out result);

        // A copy without the white space would need an array. With it, the text is not a number in the format X.
        private static ReadOnlySpan<TChar> EatAllWhitespace<TChar>(ReadOnlySpan<TChar> str, scoped ref GuidResult result)
            where TChar : unmanaged, IUtfChar<TChar> => str;

        private static byte DecodeByte<TChar>(TChar ch1, TChar ch2, ref int invalidIfNegative) where TChar : unmanaged, IUtfChar<TChar>
        {
            int value = HexConverter.FromChars(TChar.CastToUInt32(ch1), TChar.CastToUInt32(ch2));
            invalidIfNegative |= value;
            return (byte)value;
        }

        private partial struct GuidResult
        {
            internal readonly void SetFailure(ParseFailure failureKind)
            {
                if (_throwStyle != GuidParseThrowStyle.None) TrapRuntime.Trap();
            }
        }
    }
}
