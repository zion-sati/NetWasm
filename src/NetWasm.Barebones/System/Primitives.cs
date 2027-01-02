// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// x != x asks whether x is not a number.
#pragma warning disable CS1718, CS0626
namespace System
{
    // What EqualityComparer<T>, Comparer<T> and a generic method compare with.
    public interface IEquatable<T> { bool Equals(T other); }
    public interface IComparable<in T> { int CompareTo(T other); }

    public struct Boolean : IEquatable<bool>, IComparable<bool>
    {
        public readonly bool Equals(bool other) => this == other;
        public override readonly int GetHashCode() => this ? 1 : 0;
        public readonly int CompareTo(bool other) => this == other ? 0 : this ? 1 : -1;
    }

    public partial struct Char : IEquatable<char>, IComparable<char>
    {
        public const char MinValue = '\0';
        public const char MaxValue = '\uFFFF';
        public readonly bool Equals(char other) => this == other;
        public override readonly int GetHashCode() => this | this << 16;
        public readonly int CompareTo(char other) => this - other;

        public static bool IsAsciiDigit(char c) => (uint)(c - '0') <= 9;

        public static bool IsSurrogate(char c) => (c & 0xF800) == 0xD800;
        public static bool IsHighSurrogate(char c) => (c & 0xFC00) == 0xD800;
        public static bool IsLowSurrogate(char c) => (c & 0xFC00) == 0xDC00;
        public static bool IsSurrogatePair(char highSurrogate, char lowSurrogate) => IsHighSurrogate(highSurrogate) && IsLowSurrogate(lowSurrogate);
    }

    public partial struct SByte : IEquatable<sbyte>, IComparable<sbyte>
    {
        public const sbyte MinValue = -128;
        public const sbyte MaxValue = 127;
        public readonly bool Equals(sbyte other) => this == other;
        public override readonly int GetHashCode() => this;
        public readonly int CompareTo(sbyte other) => this - other;
    }

    public partial struct Byte : IEquatable<byte>, IComparable<byte>
    {
        public const byte MinValue = 0;
        public const byte MaxValue = 255;
        public readonly bool Equals(byte other) => this == other;
        public override readonly int GetHashCode() => this;
        public readonly int CompareTo(byte other) => this - other;
    }

    public partial struct Int16 : IEquatable<short>, IComparable<short>
    {
        public const short MinValue = -32768;
        public const short MaxValue = 32767;
        public readonly bool Equals(short other) => this == other;
        public override readonly int GetHashCode() => this;
        public readonly int CompareTo(short other) => this - other;
    }

    public partial struct UInt16 : IEquatable<ushort>, IComparable<ushort>
    {
        public const ushort MinValue = 0;
        public const ushort MaxValue = 65535;
        public readonly bool Equals(ushort other) => this == other;
        public override readonly int GetHashCode() => this;
        public readonly int CompareTo(ushort other) => this - other;
    }

    public partial struct Int32 : IEquatable<int>, IComparable<int>
    {
        public const int MinValue = -2147483648;
        public const int MaxValue = 2147483647;
        public readonly bool Equals(int other) => this == other;
        public override readonly int GetHashCode() => this;
        public readonly int CompareTo(int other) => this < other ? -1 : this > other ? 1 : 0;
    }

    public partial struct UInt32 : IEquatable<uint>, IComparable<uint>
    {
        public const uint MinValue = 0;
        public const uint MaxValue = 4294967295;
        public readonly bool Equals(uint other) => this == other;
        public override readonly int GetHashCode() => (int)this;
        public readonly int CompareTo(uint other) => this < other ? -1 : this > other ? 1 : 0;
    }

    public partial struct Int64 : IEquatable<long>, IComparable<long>
    {
        public const long MinValue = -9223372036854775808;
        public const long MaxValue = 9223372036854775807;
        public readonly bool Equals(long other) => this == other;
        public override readonly int GetHashCode() => (int)this ^ (int)(this >> 32);
        public readonly int CompareTo(long other) => this < other ? -1 : this > other ? 1 : 0;
    }

    public partial struct UInt64 : IEquatable<ulong>, IComparable<ulong>
    {
        public const ulong MinValue = 0;
        public const ulong MaxValue = 18446744073709551615;
        public readonly bool Equals(ulong other) => this == other;
        public override readonly int GetHashCode() => (int)this ^ (int)(this >> 32);
        public readonly int CompareTo(ulong other) => this < other ? -1 : this > other ? 1 : 0;
    }

    public partial struct IntPtr : IEquatable<nint>, IComparable<nint>
    {
        // nwc implements it, as an extern member without an attribute.
        public static extern int Size { get; }
        public static nint MinValue => ~MaxValue;
        public static nint MaxValue => unchecked((nint)(nuint.MaxValue >> 1));
        public readonly bool Equals(nint other) => this == other;
        public override readonly int GetHashCode() => ((long)this).GetHashCode();
        public readonly int CompareTo(nint other) => this < other ? -1 : this > other ? 1 : 0;
    }

    public partial struct UIntPtr : IEquatable<nuint>, IComparable<nuint>
    {
        public static extern int Size { get; }
        public static nuint MinValue => 0;
        public static nuint MaxValue => unchecked((nuint)(-1));
        public readonly bool Equals(nuint other) => this == other;
        public override readonly int GetHashCode() => ((ulong)this).GetHashCode();
        public readonly int CompareTo(nuint other) => this < other ? -1 : this > other ? 1 : 0;
    }

    // Unlike ==, Equals takes two that are not a number for the same.
    public partial struct Single : IEquatable<float>, IComparable<float>
    {
        public const float MinValue = -3.40282346638528859e+38f;
        public const float MaxValue = 3.40282346638528859e+38f;
        public const float Epsilon = 1.4e-45f;
        public const float NaN = 0f / 0f;
        public const float PositiveInfinity = 1f / 0f;
        public const float NegativeInfinity = -1f / 0f;
        public const float NegativeZero = -0f;
        public const float E = MathF.E;
        public const float Pi = MathF.PI;
        public const float Tau = MathF.Tau;

        public readonly bool Equals(float other)
        {
            float value = this;
            return value == other || value != value && other != other;
        }

        // The two zeros have one, and so have all that are not a number.
        public override readonly int GetHashCode()
        {
            float value = this;
            int bits = BitConverter.SingleToInt32Bits(value);
            return (value == 0 || value != value ? bits & 0x7F800000 : bits);
        }

        // One that is not a number comes before every number.
        public readonly int CompareTo(float other)
        {
            float value = this;
            if (value < other) return -1;
            if (value > other) return 1;
            if (value == other) return 0;
            return value == value ? 1 : other == other ? -1 : 0;
        }
    }

    public partial struct Double : IEquatable<double>, IComparable<double>
    {
        public const double MinValue = -1.7976931348623157E+308;
        public const double MaxValue = 1.7976931348623157E+308;
        public const double Epsilon = 4.9406564584124654E-324;
        public const double NaN = 0d / 0d;
        public const double PositiveInfinity = 1d / 0d;
        public const double NegativeInfinity = -1d / 0d;
        public const double NegativeZero = -0d;
        public const double E = Math.E;
        public const double Pi = Math.PI;
        public const double Tau = Math.Tau;

        public readonly bool Equals(double other)
        {
            double value = this;
            return value == other || value != value && other != other;
        }

        // The two zeros have one, and so have all that are not a number.
        public override readonly int GetHashCode()
        {
            double value = this;
            long bits = BitConverter.DoubleToInt64Bits(value);
            return (value == 0 || value != value ? bits & 0x7FF0000000000000 : bits).GetHashCode();
        }

        // One that is not a number comes before every number.
        public readonly int CompareTo(double other)
        {
            double value = this;
            if (value < other) return -1;
            if (value > other) return 1;
            if (value == other) return 0;
            return value == value ? 1 : other == other ? -1 : 0;
        }
    }
}
