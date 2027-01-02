// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Numerics;
using System.Runtime.CompilerServices;

namespace System
{
    // The decimal digits of a floating-point number, 0.d1d2d3... times ten to the power of Point. They come from exact arithmetic on
    // integers of many words, as "How to Print Floating-Point Numbers Accurately" (Steele and White) describes.
    internal unsafe ref struct DecimalDigits
    {
        internal const int Shortest = -1;

        private readonly byte* _digits;
        private readonly int _capacity;

        internal int Length;
        internal int Point;

        internal DecimalDigits(byte* digits, int capacity)
        {
            _digits = digits;
            _capacity = capacity;
            Length = 0;
            Point = 0;
        }

        // The digits that are not stored are zeros.
        internal readonly int At(int index) => (uint)index < (uint)Length ? _digits[index] : '0';

        // `count` digits in all or after the point, the last one rounded, or the fewest that are closer to the number than to any other.
        //
        // The number is rest / scale. A digit string within `margin` / scale below it, or twice that above it when the lower neighbor is
        // closer, reads as the same number.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Read(in FloatingParts value, int count, bool afterPoint)
        {
            Length = 0;
            Point = 0;
            if (value.Mantissa == 0) return;
            int words = (Math.Abs(value.Exponent) + 96) / 32;
            uint* memory = stackalloc uint[words * 4];
            var rest = new WordInteger(memory, words);
            var scale = new WordInteger(memory + words, words);
            var margin = new WordInteger(memory + words * 2, words);
            var sum = new WordInteger(memory + words * 3, words);
            int upperMargin = value.HasCloserLowerNeighbor ? 2 : 1;
            int up = Math.Max(value.Exponent, 0);
            int down = Math.Max(-value.Exponent, 0);
            rest.Set(value.Mantissa, up + upperMargin);
            scale.Set(1, down + upperMargin);
            margin.Set(1, up);
            bool shortest = count == Shortest;
            bool even = (value.Mantissa & 1) == 0;

            // An estimate that is at most one too low.
            int point = (int)Math.Ceiling((BitOperations.Log2(value.Mantissa) + value.Exponent) * 0.30102999566398119521 - 0.69);
            for (int power = point; power > 0; power--) scale.Multiply(10);
            for (int power = point; power < 0; power++)
            {
                rest.Multiply(10);
                margin.Multiply(10);
            }
            if (shortest) sum.SetSum(rest, margin, upperMargin);
            int above = (shortest ? sum : rest).CompareTo(scale);
            if (above > 0 || above == 0 && (even || !shortest))
            {
                point++;
            }
            else
            {
                rest.Multiply(10);
                margin.Multiply(10);
            }
            Point = point;

            int last = shortest ? _capacity : Math.Min(afterPoint ? point + count : count, _capacity);
            if (last < 0) return;
            if (last == 0)
            {
                // Only whether the place before the first digit rounds to 1.
                scale.Multiply(10);
                Point++;
            }
            bool low = false;
            bool high = false;
            int digit = 0;
            while (last > 0)
            {
                digit = 0;
                for (; rest.CompareTo(scale) >= 0; digit++) rest.Subtract(scale);
                if (shortest)
                {
                    sum.SetSum(rest, margin, upperMargin);
                    int below = rest.CompareTo(margin);
                    above = sum.CompareTo(scale);
                    low = below < 0 || below == 0 && even;
                    high = above > 0 || above == 0 && even;
                }
                if (low || high || Length + 1 == last || rest.IsZero) break;
                _digits[Length++] = (byte)('0' + digit);
                rest.Multiply(10);
                margin.Multiply(10);
            }
            if (low == high)
            {
                // Between two digits: the nearer one, and the even one in the middle.
                rest.Multiply(2);
                above = rest.CompareTo(scale);
                high = above > 0 || above == 0 && (digit & 1) != 0;
            }
            Append(high ? digit + 1 : digit);
        }

        // The digit 10 carries into those before it. Zeros at the end are not stored.
        private void Append(int digit)
        {
            for (; digit == 10; digit = _digits[--Length] - '0' + 1)
            {
                if (Length != 0) continue;
                digit = 1;
                Point++;
                break;
            }
            _digits[Length++] = (byte)('0' + digit);
            while (Length > 0 && _digits[Length - 1] == '0') Length--;
        }

        // Keeps that many digits. Half of the last one rounds away from zero, as in the text of a decimal.
        internal void Round(int count)
        {
            if ((uint)count < (uint)Length && _digits[count] >= '5')
            {
                Length = Math.Max(count - 1, 0);
                Append(count == 0 ? 10 : _digits[count - 1] - '0' + 1);
                return;
            }
            Length = Math.Min(Length, Math.Max(count, 0));
            while (Length > 0 && _digits[Length - 1] == '0') Length--;
            if (Length == 0) Point = 0;
        }

        // The next digit of a text.
        internal void Add(int digit, bool afterPoint)
        {
            if (digit == 0 && Length == 0)
            {
                if (afterPoint) Point--;
                return;
            }
            if (!afterPoint) Point++;
            if (Length < _capacity) _digits[Length++] = (byte)('0' + digit);
            else if (digit != 0) _digits[Length - 1] |= 1;
        }

        // The bits, without a sign, of the nearest number with that many bits of a fraction, and the even one in the middle.
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal readonly ulong ToFloating(int fractionBits, int highestExponent)
        {
            ulong infinity = (ulong)highestExponent << fractionBits;
            if (Length == 0 || Point < -400) return 0;
            if (Point > 400) return infinity;

            // The number is rest / scale, and three words are enough for the fraction and a carry.
            int words = (Math.Max(Point, Length) - Math.Min(Point, 0)) * 107 / 1024 + 4;
            uint* memory = stackalloc uint[words * 2];
            var rest = new WordInteger(memory, words);
            var scale = new WordInteger(memory + words, words);
            rest.Set(0, 0);
            scale.Set(1, 0);
            for (int index = 0; index < Length; index++) rest.Multiply(10, (uint)(_digits[index] - '0'));
            for (int power = Point - Length; power > 0; power--) rest.Multiply(10);
            for (int power = Point - Length; power < 0; power++) scale.Multiply(10);

            // Two to the power of `exponent` is the last bit of the fraction, after which the quotient has at most one bit more.
            int bias = (highestExponent >> 1) + fractionBits;
            int exponent = Math.Max(rest.BitLength - scale.BitLength - fractionBits - 1, 1 - bias);
            (exponent < 0 ? rest : scale).ShiftLeft(Math.Abs(exponent));
            ulong mantissa = rest.DivideBy(scale, fractionBits + 2);
            int half;
            if (mantissa >> fractionBits + 1 != 0)
            {
                half = (mantissa & 1) == 0 ? -1 : rest.IsZero ? 0 : 1;
                mantissa >>= 1;
                exponent++;
            }
            else
            {
                rest.Multiply(2);
                half = rest.CompareTo(scale);
            }
            if (half > 0 || half == 0 && (mantissa & 1) != 0) mantissa++;

            // The carry into the hidden bit makes the exponent one higher.
            ulong bits = (ulong)(exponent + bias - 1) << fractionBits;
            return Math.Min(bits + mantissa, infinity);
        }
    }
}
