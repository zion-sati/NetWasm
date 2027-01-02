// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Runtime.CompilerServices;

namespace System
{
    // The text of a decimal, and the conversions that CoreLib writes with a catch or with UInt128. The methods without a format cost less.
    public readonly partial struct Decimal : IComparable<decimal>, IEquatable<decimal>
    {
        public bool TryFormat(Span<char> destination, out int charsWritten) => Number.TryWrite(this, destination, out charsWritten);
        public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider provider = null) =>
            Number.TryFormat(this, format, destination, out charsWritten);

        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten) => Number.TryWrite(this, utf8Destination, out bytesWritten);
        public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider provider = null) =>
            Number.TryFormat(this, format, utf8Destination, out bytesWritten);

        public static decimal Parse(ReadOnlySpan<char> s, NumberStyles style = NumberStyles.Number, IFormatProvider provider = null)
        {
            if (!TryParse(s, style, provider, out decimal result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<char> s, out decimal result) => TryParse(s, NumberStyles.Number, null, out result);
        public static bool TryParse(ReadOnlySpan<char> s, NumberStyles style, IFormatProvider provider, out decimal result) =>
            Number.TryParse(s, style, out result);

        public static decimal Parse(ReadOnlySpan<byte> utf8Text, NumberStyles style = NumberStyles.Number, IFormatProvider provider = null)
        {
            if (!TryParse(utf8Text, style, provider, out decimal result)) TrapRuntime.Trap();
            return result;
        }

        public static bool TryParse(ReadOnlySpan<byte> utf8Text, out decimal result) =>
            TryParse(utf8Text, NumberStyles.Number, null, out result);
        public static bool TryParse(ReadOnlySpan<byte> utf8Text, NumberStyles style, IFormatProvider provider, out decimal result) =>
            Number.TryParse(utf8Text, style, out result);

        public static byte ToByte(decimal value) => checked((byte)ToUInt32(value));
        public static sbyte ToSByte(decimal value) => checked((sbyte)ToInt32(value));
        public static short ToInt16(decimal value) => checked((short)ToInt32(value));
        public static ushort ToUInt16(decimal value) => checked((ushort)ToUInt32(value));
        public static explicit operator char(decimal value) => (char)ToUInt16(value);

        private static decimal Round(ref decimal d, int decimals, MidpointRounding mode)
        {
            if ((uint)decimals > 28 || (uint)mode > (uint)MidpointRounding.ToPositiveInfinity) TrapRuntime.Trap();
            int scale = d.Scale - decimals;
            if (scale > 0) DecCalc.InternalRound(ref AsMutable(ref d), (uint)scale, mode);
            return d;
        }

        private partial struct DecCalc
        {
            internal static void VarDecFromR4(float input, out DecCalc result) => result = AsMutable(Number.ToDecimal(new FloatingParts(input)));
            internal static void VarDecFromR8(double input, out DecCalc result) => result = AsMutable(Number.ToDecimal(new FloatingParts(input)));

            private static DecCalc AsMutable(decimal value) => Unsafe.BitCast<decimal, DecCalc>(value);

            internal static float VarR4FromDec(in decimal value) => Number.ToSingle(value);
            internal static double VarR8FromDec(in decimal value) => Number.ToDouble(value);

            private static PowerOvflTable PowerOvflValues => default;

            // CoreLib has an array. The largest 96-bit number that stays one when 10 to the power of index + 1 multiplies it, as
            // floor((2^96 - 1) / 10^(index + 1)).
            private readonly struct PowerOvflTable
            {
                private static ReadOnlySpan<uint> Words =>
                [
                    429496729, 2576980377, 2576980377,
                    42949672, 4123168604, 687194767,
                    4294967, 1271310319, 2645699854,
                    429496, 3133608139, 694066715,
                    42949, 2890341191, 2216890319,
                    4294, 4154504685, 2369172679,
                    429, 2133437386, 4102387834,
                    42, 4078814305, 410238783,
                ];

                internal PowerOvfl this[int index] => new PowerOvfl(Words[index * 3], Words[index * 3 + 1], Words[index * 3 + 2]);
            }
        }
    }
}
