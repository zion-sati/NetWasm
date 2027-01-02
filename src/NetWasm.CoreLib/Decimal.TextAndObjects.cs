// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
//
// From dotnet/runtime v11.0.0 (deae2e32bf0e018e09d64597b7c59b62b73bb3ce), src/libraries/System.Private.CoreLib/src/System/Decimal.cs.
// NetWasm deviation: the members that need strings, arrays, objects, Int128 or a catch are apart, so that a library without those can share
// the rest.

using System.Buffers.Binary;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace System
{
    public readonly partial struct Decimal
        : ISpanFormattable,
          IComparable,
          IConvertible,
          IComparable<decimal>,
          IEquatable<decimal>,
          // NetWasm: no ISerializable or IDeserializationCallback; there is no SerializationInfo.
          IFloatingPoint<decimal>,
          IMinMaxValue<decimal>,
          IUtf8SpanFormattable
    {
        // Constructs a Decimal from an integer array containing a binary
        // representation. The bits argument must be a non-null integer
        // array with four elements. bits[0], bits[1], and
        // bits[2] contain the low, middle, and high 32 bits of the 96-bit
        // integer part of the Decimal. bits[3] contains the scale factor
        // and sign of the Decimal: bits 0-15 (the lower word) are unused and must
        // be zero; bits 16-23 must contain a value between 0 and 28, indicating
        // the power of 10 to divide the 96-bit integer part by to produce the
        // Decimal value; bits 24-30 are unused and must be zero; and finally bit
        // 31 indicates the sign of the Decimal value, 0 meaning positive and 1
        // meaning negative.
        //
        // Note that there are several possible binary representations for the
        // same numeric value. For example, the value 1 can be represented as {1,
        // 0, 0, 0} (integer value 1 with a scale factor of 0) and equally well as
        // {1000, 0, 0, 0x30000} (integer value 1000 with a scale factor of 3).
        // The possible binary representations of a particular value are all
        // equally valid, and all are numerically equivalent.
        //
        public Decimal(int[] bits) :
            this((ReadOnlySpan<int>)(bits ?? throw new ArgumentNullException(nameof(bits))))
        {
        }

        // Compares this object to another object, returning an integer that
        // indicates the relationship.
        // Returns a value less than zero if this  object
        // null is considered to be less than any instance.
        // If object is not of type Decimal, this method throws an ArgumentException.
        //
        public int CompareTo(object? value)
        {
            if (value == null)
                return 1;
            if (!(value is decimal))
                throw new ArgumentException(SR.Arg_MustBeDecimal);

            decimal other = (decimal)value;
            return DecCalc.VarDecCmp(in this, in other);
        }

        // NetWasm: upstream's ToString(format, provider), TryFormat, Parse and TryParse members are in
        // Decimal.GenericMath.cs. ToString() and the overloads given neither a format nor a provider
        // write the general form without NumberFormatInfo (DecimalMath.Format, below).

        // Returns a binary representation of a Decimal. The return value is an
        // integer array with four elements. Elements 0, 1, and 2 contain the low,
        // middle, and high 32 bits of the 96-bit integer part of the Decimal.
        // Element 3 contains the scale factor and sign of the Decimal: bits 0-15
        // (the lower word) are unused; bits 16-23 contain a value between 0 and
        // 28, indicating the power of 10 to divide the 96-bit integer part by to
        // produce the Decimal value; bits 24-30 are unused; and finally bit 31
        // indicates the sign of the Decimal value, 0 meaning positive and 1
        // meaning negative.
        //
        public static int[] GetBits(decimal d)
        {
            return [(int)d.Low, (int)d.Mid, (int)d.High, d._flags];
        }

        // Converts a Decimal to an unsigned byte. The Decimal value is rounded
        // towards zero to the nearest integer value, and the result of this
        // operation is returned as a byte.
        //
        public static byte ToByte(decimal value)
        {
            uint temp;
            try
            {
                temp = ToUInt32(value);
            }
            catch (OverflowException)
            {
                Number.ThrowOverflowException<byte>();
                throw;
            }
            if (temp != (byte)temp) Number.ThrowOverflowException<byte>();
            return (byte)temp;
        }

        // Converts a Decimal to a signed byte. The Decimal value is rounded
        // towards zero to the nearest integer value, and the result of this
        // operation is returned as a byte.
        //
        [CLSCompliant(false)]
        public static sbyte ToSByte(decimal value)
        {
            int temp;
            try
            {
                temp = ToInt32(value);
            }
            catch (OverflowException)
            {
                Number.ThrowOverflowException<sbyte>();
                throw;
            }
            if (temp != (sbyte)temp) Number.ThrowOverflowException<sbyte>();
            return (sbyte)temp;
        }

        // Converts a Decimal to a short. The Decimal value is
        // rounded towards zero to the nearest integer value, and the result of
        // this operation is returned as a short.
        //
        public static short ToInt16(decimal value)
        {
            int temp;
            try
            {
                temp = ToInt32(value);
            }
            catch (OverflowException)
            {
                Number.ThrowOverflowException<short>();
                throw;
            }
            if (temp != (short)temp) Number.ThrowOverflowException<short>();
            return (short)temp;
        }

        // Converts a Decimal to an ushort. The Decimal
        // value is rounded towards zero to the nearest integer value, and the
        // result of this operation is returned as an ushort.
        //
        [CLSCompliant(false)]
        public static ushort ToUInt16(decimal value)
        {
            uint temp;
            try
            {
                temp = ToUInt32(value);
            }
            catch (OverflowException)
            {
                Number.ThrowOverflowException<ushort>();
                throw;
            }
            if (temp != (ushort)temp) Number.ThrowOverflowException<ushort>();
            return (ushort)temp;
        }

        public static explicit operator char(decimal value)
        {
            ushort temp;
            try
            {
                temp = ToUInt16(value);
            }
            catch (OverflowException e)
            {
                throw new OverflowException(SR.Overflow_Char, e);
            }
            return (char)temp;
        }

        internal static Half VarHalfFromDec(in decimal value) => DecCalc.VarHalfFromDec(in value);

        internal static BFloat16 VarBFloat16FromDec(in decimal value) => DecCalc.VarBFloat16FromDec(in value);

        //
        // IConvertible implementation
        //

        public TypeCode GetTypeCode()
        {
            return TypeCode.Decimal;
        }

        bool IConvertible.ToBoolean(IFormatProvider? provider)
        {
            return Convert.ToBoolean(this);
        }

        char IConvertible.ToChar(IFormatProvider? provider)
        {
            throw new InvalidCastException("Invalid cast from 'Decimal' to 'Char'."); // NetWasm: SR.Format's text, as above.
        }

        sbyte IConvertible.ToSByte(IFormatProvider? provider)
        {
            return Convert.ToSByte(this);
        }

        byte IConvertible.ToByte(IFormatProvider? provider)
        {
            return Convert.ToByte(this);
        }

        short IConvertible.ToInt16(IFormatProvider? provider)
        {
            return Convert.ToInt16(this);
        }

        ushort IConvertible.ToUInt16(IFormatProvider? provider)
        {
            return Convert.ToUInt16(this);
        }

        int IConvertible.ToInt32(IFormatProvider? provider)
        {
            return Convert.ToInt32(this);
        }

        uint IConvertible.ToUInt32(IFormatProvider? provider)
        {
            return Convert.ToUInt32(this);
        }

        long IConvertible.ToInt64(IFormatProvider? provider)
        {
            return Convert.ToInt64(this);
        }

        ulong IConvertible.ToUInt64(IFormatProvider? provider)
        {
            return Convert.ToUInt64(this);
        }

        float IConvertible.ToSingle(IFormatProvider? provider)
        {
            return DecCalc.VarR4FromDec(in this);
        }

        double IConvertible.ToDouble(IFormatProvider? provider)
        {
            return DecCalc.VarR8FromDec(in this);
        }

        decimal IConvertible.ToDecimal(IFormatProvider? provider)
        {
            return this;
        }

        DateTime IConvertible.ToDateTime(IFormatProvider? provider)
        {
            throw new InvalidCastException("Invalid cast from 'Decimal' to 'DateTime'."); // NetWasm: SR.Format's text, as above.
        }

        object IConvertible.ToType(Type type, IFormatProvider? provider)
        {
            return Convert.DefaultToType((IConvertible)this, type, provider);
        }

        // NetWasm: Parse(string) and TryParse(string?, out decimal) are upstream's. The rest is not:
        // DecimalMath writes the general form without NumberFormatInfo.

        private const int MaximumScale = 28;

        private Decimal(uint low, uint middle, uint high, bool negative, int scale)
        {
            _lo64 = low | ((ulong)middle << 32);
            _hi32 = high;
            _flags = (scale << ScaleShift) | (negative ? SignMask : 0);
        }

        public static decimal Parse(string s) => Parse(s, NumberStyles.Number, provider: null);

        public static bool TryParse([NotNullWhen(true)] string? s, out decimal result) => TryParse(s, NumberStyles.Number, provider: null, out result);

        public override string ToString() => DecimalMath.Format(this);

        // What ToString(provider) writes, into a destination, for Number.TryFormatWithoutFormat.
        internal static bool TryFormatWithoutFormat(decimal value, NumberFormatInfo? info, Span<char> destination, out int charsWritten)
        {
            var builder = new Text.ValueStringBuilder(destination);
            DecimalMath.AppendFormat(ref builder, value, info);
            return builder.TryCopyTo(destination, out charsWritten);
        }

        private bool IsNegativeValue => _flags < 0;

        private bool IsZero => (_lo64 | _hi32) == 0;

        private static decimal Round(ref decimal d, int decimals, MidpointRounding mode)
        {
            if ((uint)decimals > 28)
                throw new ArgumentOutOfRangeException(nameof(decimals), SR.ArgumentOutOfRange_DecimalRound);
            if ((uint)mode > (uint)MidpointRounding.ToPositiveInfinity)
                // NetWasm: SR.Format's text built without composite formatting, which would link
                // every reachable IFormattable (DateTime's time zones included). An undefined
                // MidpointRounding formats as its number.
                throw new ArgumentException("The value '" + ((int)mode).ToString() + "' is not valid for this usage of the type MidpointRounding.", nameof(mode));

            int scale = d.Scale - decimals;
            if (scale > 0)
                DecCalc.InternalRound(ref AsMutable(ref d), (uint)scale, mode);
            return d;
        }

        private static class DecimalMath
        {

            internal static decimal Round(decimal value, int decimals, MidpointRounding mode)
            {
                if (value.Scale <= decimals)
                {
                    return value;
                }
                DecCalc.InternalRound(
                    ref AsMutable(ref value),
                    (uint)(value.Scale - decimals),
                    mode);
                return value;
            }

            internal struct WideInteger
            {
                internal uint Part0;
                internal uint Part1;
                internal uint Part2;
                internal uint Part3;
                internal uint Part4;
                internal uint Part5;

                internal int Length => 6;

                internal uint this[int index]
                {
                    get
                    {
                        if (index == 0) return Part0;
                        if (index == 1) return Part1;
                        if (index == 2) return Part2;
                        if (index == 3) return Part3;
                        if (index == 4) return Part4;
                        if (index == 5) return Part5;
                        return 0;
                    }
                    set
                    {
                        if (index == 0) Part0 = value;
                        else if (index == 1) Part1 = value;
                        else if (index == 2) Part2 = value;
                        else if (index == 3) Part3 = value;
                        else if (index == 4) Part4 = value;
                        else if (index == 5) Part5 = value;
                    }
                }
            }

            // The general form with the info's symbols, or the current culture's mirrors without one.
            internal static string Format(decimal value, NumberFormatInfo? info = null)
            {
                var builder = new Text.ValueStringBuilder(32);
                AppendFormat(ref builder, value, info);
                return builder.ToString();
            }

            internal static void AppendFormat(scoped ref Text.ValueStringBuilder builder, decimal value, NumberFormatInfo? info = null)
            {
                var coefficient = Coefficient(value);
                var digits = ToDigits(coefficient);
                var scale = value.Scale;
                var integerDigits = digits.Length - scale;
                // A negative zero formats as zero, as upstream's NumberToString does.
                if (value.IsNegativeValue && value != 0m)
                {
                    builder.Append((info is null ? NumberFormatInfo.CurrentNegativeSignTChar<char>() : info.NegativeSignTChar<char>()));
                }
                if (scale == 0)
                {
                    builder.Append(digits);
                    return;
                }
                if (integerDigits <= 0)
                {
                    builder.Append('0');
                    builder.Append((info is null ? NumberFormatInfo.CurrentNumberDecimalSeparatorTChar<char>() : info.NumberDecimalSeparatorTChar<char>()));
                    for (var zero = integerDigits; zero < 0; zero++)
                    {
                        builder.Append('0');
                    }
                    builder.Append(digits);
                    return;
                }
                for (var index = 0; index < digits.Length; index++)
                {
                    if (index == integerDigits)
                    {
                        builder.Append((info is null ? NumberFormatInfo.CurrentNumberDecimalSeparatorTChar<char>() : info.NumberDecimalSeparatorTChar<char>()));
                    }
                    builder.Append(digits[index]);
                }
            }

            private static decimal Create(WideInteger coefficient, int scale, bool negative)
            {
                if (scale < 0)
                {
                    MultiplyPower10(ref coefficient, -scale);
                    scale = 0;
                }
                if (scale <= MaximumScale && Fits96(coefficient))
                {
                    return CreateUnchecked(coefficient, scale, negative);
                }
                if (scale == 0)
                {
                    throw new OverflowException();
                }
                var minimumRemoval = scale > MaximumScale ? scale - MaximumScale : 0;
                return CreateAtRemoval(coefficient, scale, negative, minimumRemoval);
            }

            private static decimal CreateAtRemoval(
                WideInteger coefficient,
                int scale,
                bool negative,
                int removal)
            {
                if (removal > scale)
                {
                    throw new OverflowException();
                }
                var divisor = Power10(removal);
                var division = DivRem(coefficient, divisor);
                RoundQuotient(ref division.Quotient, division.Remainder, divisor, negative,
                    MidpointRounding.ToEven);
                return Fits96(division.Quotient)
                    ? CreateUnchecked(division.Quotient, scale - removal, negative)
                    : CreateAtRemoval(coefficient, scale, negative, removal + 1);
            }

            private static decimal CreateUnchecked(WideInteger coefficient, int scale, bool negative) =>
                new(
                    coefficient[0],
                    coefficient.Length > 1 ? coefficient[1] : 0,
                    coefficient.Length > 2 ? coefficient[2] : 0,
                    negative,
                    scale);

            internal static WideInteger Coefficient(decimal value)
            {
                var low = value.Low;
                var middle = value.Mid;
                var high = value.High;
                var result = new WideInteger();
                result[0] = low;
                result[1] = middle;
                result[2] = high;
                return result;
            }

            private static void RoundQuotient(
                ref WideInteger quotient,
                WideInteger remainder,
                WideInteger divisor,
                bool negative,
                MidpointRounding mode)
            {
                if (IsZero(remainder))
                {
                    return;
                }
                var increment = mode switch
                {
                    MidpointRounding.ToZero => false,
                    MidpointRounding.ToNegativeInfinity => negative,
                    MidpointRounding.ToPositiveInfinity => !negative,
                    MidpointRounding.AwayFromZero => Compare(MultiplyWord(remainder, 2), divisor) >= 0,
                    _ => Compare(MultiplyWord(remainder, 2), divisor) > 0 ||
                         Compare(MultiplyWord(remainder, 2), divisor) == 0 &&
                         (quotient[0] & 1) != 0,
                };
                if (increment)
                {
                    AddWordInPlace(ref quotient, 1);
                }
            }

            internal static char[] ToDigits(WideInteger value)
            {
                if (IsZero(value))
                {
                    return ['0'];
                }
                var work = Copy(value);
                var reversed = new char[work.Length * 10];
                var length = 0;
                while (!IsZero(work))
                {
                    work = DivideWord(work, 10, out var remainder);
                    reversed[length++] = (char)('0' + remainder);
                }
                var result = new char[length];
                for (var index = 0; index < length; index++)
                {
                    result[index] = reversed[length - index - 1];
                }
                return result;
            }

            private static WideInteger Power10(int power)
            {
                var result = CopyWithCapacity(FromUInt64(1), 6);
                MultiplyPower10(ref result, power);
                return result;
            }

            private static void MultiplyPower10(ref WideInteger value, int power)
            {
                if (!TryMultiplyPower10(ref value, power))
                {
                    throw new OverflowException();
                }
            }

            private static bool TryMultiplyPower10(ref WideInteger value, int power)
            {
                var result = value;
                while (power >= 9)
                {
                    if (!TryMultiplyWordInPlace(ref result, 1_000_000_000U))
                    {
                        return false;
                    }
                    power -= 9;
                }
                if (power != 0 &&
                    !TryMultiplyWordInPlace(ref result, Power10Word(power)))
                {
                    return false;
                }
                value = result;
                return true;
            }

            private static uint Power10Word(int power)
            {
                if (power == 1) return 10U;
                if (power == 2) return 100U;
                if (power == 3) return 1_000U;
                if (power == 4) return 10_000U;
                if (power == 5) return 100_000U;
                if (power == 6) return 1_000_000U;
                if (power == 7) return 10_000_000U;
                if (power == 8) return 100_000_000U;
                if (power == 9) return 1_000_000_000U;
                return 1U;
            }

            private static WideInteger MultiplyWord(WideInteger value, uint multiplier)
            {
                var result = CopyWithCapacity(value, SignificantLength(value) + 1);
                MultiplyWordInPlace(ref result, multiplier);
                return Trim(result);
            }

            private static void MultiplyWordInPlace(ref WideInteger value, uint multiplier)
            {
                if (!TryMultiplyWordInPlace(ref value, multiplier))
                {
                    throw new OverflowException();
                }
            }

            private static bool TryMultiplyWordInPlace(
                ref WideInteger value,
                uint multiplier)
            {
                var carry = 0UL;
                for (var index = 0; index < value.Length; index++)
                {
                    var product = (ulong)value[index] * multiplier + carry;
                    value[index] = (uint)product;
                    carry = product >> 32;
                }
                if (carry != 0)
                {
                    return false;
                }
                return true;
            }

            private static void AddWordInPlace(ref WideInteger value, uint addition)
            {
                var carry = (ulong)addition;
                for (var index = 0; index < value.Length; index++)
                {
                    if (carry != 0)
                    {
                        var sum = value[index] + carry;
                        value[index] = (uint)sum;
                        carry = sum >> 32;
                    }
                }
                if (carry != 0)
                {
                    throw new OverflowException();
                }
            }

            internal static WideInteger DivideWord(WideInteger value, uint divisor, out uint remainder)
            {
                var result = new WideInteger();
                var carry = 0UL;
                for (var index = value.Length - 1; index >= 0; index--)
                {
                    var dividend = (carry << 32) | value[index];
                    result[index] = (uint)(dividend / divisor);
                    carry = dividend % divisor;
                }
                remainder = (uint)carry;
                return Trim(result);
            }

            private struct DivisionResult(WideInteger quotient, WideInteger remainder)
            {
                internal WideInteger Quotient = quotient;
                internal WideInteger Remainder = remainder;
            }

            private static DivisionResult DivRem(WideInteger dividend, WideInteger divisor)
            {
                if (IsZero(divisor))
                {
                    throw new DivideByZeroException();
                }
                if (Compare(dividend, divisor) < 0)
                {
                    return new DivisionResult(ZeroValue(), Copy(dividend));
                }
                var quotient = new WideInteger();
                var remainder = new WideInteger();
                var bitCount = BitLength(dividend);
                for (var bit = bitCount - 1; bit >= 0; bit--)
                {
                    ShiftLeftOne(ref remainder);
                    if ((dividend[bit >> 5] & (1U << (bit & 31))) != 0)
                    {
                        remainder[0] |= 1;
                    }
                    if (Compare(remainder, divisor) >= 0)
                    {
                        SubtractInPlace(ref remainder, divisor);
                        quotient[bit >> 5] |= 1U << (bit & 31);
                    }
                }
                return new DivisionResult(Trim(quotient), Trim(remainder));
            }

            private static void SubtractInPlace(ref WideInteger left, WideInteger right)
            {
                var borrow = 0UL;
                for (var index = 0; index < left.Length; index++)
                {
                    var subtrahend = right[index] + borrow;
                    var value = left[index];
                    left[index] = (uint)(value - subtrahend);
                    borrow = value < subtrahend ? 1UL : 0UL;
                }
            }

            private static void ShiftLeftOne(ref WideInteger value)
            {
                var carry = 0U;
                for (var index = 0; index < value.Length; index++)
                {
                    var next = value[index] >> 31;
                    value[index] = (value[index] << 1) | carry;
                    carry = next;
                }
                if (carry != 0)
                {
                    throw new OverflowException();
                }
            }

            private static int Compare(WideInteger left, WideInteger right)
            {
                var leftLength = SignificantLength(left);
                var rightLength = SignificantLength(right);
                if (leftLength != rightLength)
                {
                    return leftLength < rightLength ? -1 : 1;
                }
                var result = 0;
                for (var index = leftLength - 1; index >= 0; index--)
                {
                    if (result == 0 && left[index] != right[index])
                    {
                        result = left[index] < right[index] ? -1 : 1;
                    }
                }
                return result;
            }

            private static int BitLength(WideInteger value)
            {
                var length = SignificantLength(value);
                var high = value[length - 1];
                var bits = (length - 1) * 32;
                while (high != 0)
                {
                    high >>= 1;
                    bits++;
                }
                return bits;
            }

            private static bool Fits96(WideInteger value) => SignificantLength(value) <= 3;

            private static bool IsZero(WideInteger value) => SignificantLength(value) == 1 && value[0] == 0;

            private static WideInteger ZeroValue() => new();

            private static WideInteger FromUInt64(ulong value) => new()
            {
                Part0 = (uint)value,
                Part1 = (uint)(value >> 32),
            };

            private static WideInteger Copy(WideInteger value) => value;

            private static WideInteger CopyWithCapacity(WideInteger value, int capacity) => value;

            private static WideInteger Trim(WideInteger value) => value;

            private static int SignificantLength(WideInteger value)
            {
                var length = value.Length;
                for (var index = value.Length - 1; index > 0; index--)
                {
                    if (length == index + 1 && value[index] == 0)
                    {
                        length--;
                    }
                }
                return length;
            }
        }
    }
}
