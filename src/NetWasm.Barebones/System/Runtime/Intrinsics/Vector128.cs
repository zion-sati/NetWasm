// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Cut down from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Runtime/Intrinsics/Vector128.cs
// NetWasm: the members of WebAssembly's 128 bits. nwc implements those that call themselves, one or a few instructions each.

using System.Numerics;
using System.Runtime.CompilerServices;

namespace System.Runtime.Intrinsics
{
    public static partial class Vector128
    {
        public static bool IsHardwareAccelerated => true;

        // The same 16 bytes with another element type.
        [Intrinsic] public static Vector128<TTo> As<TFrom, TTo>(this Vector128<TFrom> vector) => As<TFrom, TTo>(vector);
        [Intrinsic] public static Vector128<byte> AsByte<T>(this Vector128<T> vector) => AsByte(vector);
        [Intrinsic] public static Vector128<sbyte> AsSByte<T>(this Vector128<T> vector) => AsSByte(vector);
        [Intrinsic] public static Vector128<short> AsInt16<T>(this Vector128<T> vector) => AsInt16(vector);
        [Intrinsic] public static Vector128<ushort> AsUInt16<T>(this Vector128<T> vector) => AsUInt16(vector);
        [Intrinsic] public static Vector128<int> AsInt32<T>(this Vector128<T> vector) => AsInt32(vector);
        [Intrinsic] public static Vector128<uint> AsUInt32<T>(this Vector128<T> vector) => AsUInt32(vector);
        [Intrinsic] public static Vector128<long> AsInt64<T>(this Vector128<T> vector) => AsInt64(vector);
        [Intrinsic] public static Vector128<ulong> AsUInt64<T>(this Vector128<T> vector) => AsUInt64(vector);
        [Intrinsic] public static Vector128<nint> AsNInt<T>(this Vector128<T> vector) => AsNInt(vector);
        [Intrinsic] public static Vector128<nuint> AsNUInt<T>(this Vector128<T> vector) => AsNUInt(vector);
        [Intrinsic] public static Vector128<float> AsSingle<T>(this Vector128<T> vector) => AsSingle(vector);
        [Intrinsic] public static Vector128<double> AsDouble<T>(this Vector128<T> vector) => AsDouble(vector);

        // Arithmetic.
        [Intrinsic] public static Vector128<T> Add<T>(Vector128<T> left, Vector128<T> right) => Add(left, right);
        [Intrinsic] public static Vector128<T> Subtract<T>(Vector128<T> left, Vector128<T> right) => Subtract(left, right);
        [Intrinsic] public static Vector128<T> Multiply<T>(Vector128<T> left, Vector128<T> right) => Multiply(left, right);
        [Intrinsic] public static Vector128<T> Divide<T>(Vector128<T> left, Vector128<T> right) => Divide(left, right);
        [Intrinsic] public static Vector128<T> Multiply<T>(Vector128<T> left, T right) => Multiply(left, right);
        [Intrinsic] public static Vector128<T> Multiply<T>(T left, Vector128<T> right) => Multiply(left, right);
        [Intrinsic] public static Vector128<T> Divide<T>(Vector128<T> left, T right) => Divide(left, right);
        [Intrinsic] public static Vector128<float> MultiplyAddEstimate(Vector128<float> left, Vector128<float> right, Vector128<float> addend) => MultiplyAddEstimate(left, right, addend);
        [Intrinsic] public static Vector128<double> MultiplyAddEstimate(Vector128<double> left, Vector128<double> right, Vector128<double> addend) => MultiplyAddEstimate(left, right, addend);
        [Intrinsic] public static Vector128<T> Negate<T>(Vector128<T> vector) => Negate(vector);
        [Intrinsic] public static Vector128<T> Abs<T>(Vector128<T> vector) => Abs(vector);
        [Intrinsic] public static Vector128<T> Sqrt<T>(Vector128<T> vector) => Sqrt(vector);
        [Intrinsic] public static Vector128<T> Min<T>(Vector128<T> left, Vector128<T> right) => Min(left, right);
        [Intrinsic] public static Vector128<T> Max<T>(Vector128<T> left, Vector128<T> right) => Max(left, right);
        [Intrinsic] public static Vector128<T> MinNative<T>(Vector128<T> left, Vector128<T> right) => MinNative(left, right);
        [Intrinsic] public static Vector128<T> MaxNative<T>(Vector128<T> left, Vector128<T> right) => MaxNative(left, right);
        public static Vector128<T> Clamp<T>(Vector128<T> value, Vector128<T> min, Vector128<T> max) => Min(Max(value, min), max);
        public static Vector128<T> ClampNative<T>(Vector128<T> value, Vector128<T> min, Vector128<T> max) => MinNative(MaxNative(value, min), max);
        [Intrinsic] public static T Sum<T>(Vector128<T> vector) => Sum(vector);
        public static T Dot<T>(Vector128<T> left, Vector128<T> right) => Sum(left * right);
        [Intrinsic] public static Vector128<float> Floor(Vector128<float> vector) => Floor(vector);
        [Intrinsic] public static Vector128<double> Floor(Vector128<double> vector) => Floor(vector);
        [Intrinsic] public static Vector128<float> Ceiling(Vector128<float> vector) => Ceiling(vector);
        [Intrinsic] public static Vector128<double> Ceiling(Vector128<double> vector) => Ceiling(vector);
        [Intrinsic] public static Vector128<float> Truncate(Vector128<float> vector) => Truncate(vector);
        [Intrinsic] public static Vector128<double> Truncate(Vector128<double> vector) => Truncate(vector);
        [Intrinsic] public static Vector128<float> Round(Vector128<float> vector) => Round(vector);
        [Intrinsic] public static Vector128<double> Round(Vector128<double> vector) => Round(vector);

        // Bits.
        [Intrinsic] public static Vector128<T> BitwiseAnd<T>(Vector128<T> left, Vector128<T> right) => BitwiseAnd(left, right);
        [Intrinsic] public static Vector128<T> BitwiseOr<T>(Vector128<T> left, Vector128<T> right) => BitwiseOr(left, right);
        [Intrinsic] public static Vector128<T> Xor<T>(Vector128<T> left, Vector128<T> right) => Xor(left, right);
        [Intrinsic] public static Vector128<T> AndNot<T>(Vector128<T> left, Vector128<T> right) => AndNot(left, right);
        [Intrinsic] public static Vector128<T> OnesComplement<T>(Vector128<T> vector) => OnesComplement(vector);
        [Intrinsic] public static Vector128<T> ConditionalSelect<T>(Vector128<T> condition, Vector128<T> left, Vector128<T> right) => ConditionalSelect(condition, left, right);
        [Intrinsic] public static uint ExtractMostSignificantBits<T>(this Vector128<T> vector) => ExtractMostSignificantBits(vector);
        public static Vector128<byte> ShiftLeft(Vector128<byte> vector, int shiftCount) => vector << shiftCount;
        public static Vector128<sbyte> ShiftLeft(Vector128<sbyte> vector, int shiftCount) => vector << shiftCount;
        public static Vector128<short> ShiftLeft(Vector128<short> vector, int shiftCount) => vector << shiftCount;
        public static Vector128<ushort> ShiftLeft(Vector128<ushort> vector, int shiftCount) => vector << shiftCount;
        public static Vector128<int> ShiftLeft(Vector128<int> vector, int shiftCount) => vector << shiftCount;
        public static Vector128<uint> ShiftLeft(Vector128<uint> vector, int shiftCount) => vector << shiftCount;
        public static Vector128<long> ShiftLeft(Vector128<long> vector, int shiftCount) => vector << shiftCount;
        public static Vector128<ulong> ShiftLeft(Vector128<ulong> vector, int shiftCount) => vector << shiftCount;
        public static Vector128<nint> ShiftLeft(Vector128<nint> vector, int shiftCount) => vector << shiftCount;
        public static Vector128<nuint> ShiftLeft(Vector128<nuint> vector, int shiftCount) => vector << shiftCount;
        public static Vector128<sbyte> ShiftRightArithmetic(Vector128<sbyte> vector, int shiftCount) => vector >> shiftCount;
        public static Vector128<short> ShiftRightArithmetic(Vector128<short> vector, int shiftCount) => vector >> shiftCount;
        public static Vector128<int> ShiftRightArithmetic(Vector128<int> vector, int shiftCount) => vector >> shiftCount;
        public static Vector128<long> ShiftRightArithmetic(Vector128<long> vector, int shiftCount) => vector >> shiftCount;
        public static Vector128<nint> ShiftRightArithmetic(Vector128<nint> vector, int shiftCount) => vector >> shiftCount;
        public static Vector128<byte> ShiftRightLogical(Vector128<byte> vector, int shiftCount) => vector >>> shiftCount;
        public static Vector128<sbyte> ShiftRightLogical(Vector128<sbyte> vector, int shiftCount) => vector >>> shiftCount;
        public static Vector128<short> ShiftRightLogical(Vector128<short> vector, int shiftCount) => vector >>> shiftCount;
        public static Vector128<ushort> ShiftRightLogical(Vector128<ushort> vector, int shiftCount) => vector >>> shiftCount;
        public static Vector128<int> ShiftRightLogical(Vector128<int> vector, int shiftCount) => vector >>> shiftCount;
        public static Vector128<uint> ShiftRightLogical(Vector128<uint> vector, int shiftCount) => vector >>> shiftCount;
        public static Vector128<long> ShiftRightLogical(Vector128<long> vector, int shiftCount) => vector >>> shiftCount;
        public static Vector128<ulong> ShiftRightLogical(Vector128<ulong> vector, int shiftCount) => vector >>> shiftCount;
        public static Vector128<nint> ShiftRightLogical(Vector128<nint> vector, int shiftCount) => vector >>> shiftCount;
        public static Vector128<nuint> ShiftRightLogical(Vector128<nuint> vector, int shiftCount) => vector >>> shiftCount;

        // Comparisons. A lane of the result has all its bits set where the comparison holds.
        [Intrinsic] public static Vector128<T> Equals<T>(Vector128<T> left, Vector128<T> right) => Equals(left, right);
        [Intrinsic] public static bool EqualsAll<T>(Vector128<T> left, Vector128<T> right) => EqualsAll(left, right);
        [Intrinsic] public static bool EqualsAny<T>(Vector128<T> left, Vector128<T> right) => EqualsAny(left, right);
        [Intrinsic] public static Vector128<T> GreaterThan<T>(Vector128<T> left, Vector128<T> right) => GreaterThan(left, right);
        [Intrinsic] public static bool GreaterThanAll<T>(Vector128<T> left, Vector128<T> right) => GreaterThanAll(left, right);
        [Intrinsic] public static bool GreaterThanAny<T>(Vector128<T> left, Vector128<T> right) => GreaterThanAny(left, right);
        [Intrinsic] public static Vector128<T> GreaterThanOrEqual<T>(Vector128<T> left, Vector128<T> right) => GreaterThanOrEqual(left, right);
        [Intrinsic] public static bool GreaterThanOrEqualAll<T>(Vector128<T> left, Vector128<T> right) => GreaterThanOrEqualAll(left, right);
        [Intrinsic] public static bool GreaterThanOrEqualAny<T>(Vector128<T> left, Vector128<T> right) => GreaterThanOrEqualAny(left, right);
        [Intrinsic] public static Vector128<T> LessThan<T>(Vector128<T> left, Vector128<T> right) => LessThan(left, right);
        [Intrinsic] public static bool LessThanAll<T>(Vector128<T> left, Vector128<T> right) => LessThanAll(left, right);
        [Intrinsic] public static bool LessThanAny<T>(Vector128<T> left, Vector128<T> right) => LessThanAny(left, right);
        [Intrinsic] public static Vector128<T> LessThanOrEqual<T>(Vector128<T> left, Vector128<T> right) => LessThanOrEqual(left, right);
        [Intrinsic] public static bool LessThanOrEqualAll<T>(Vector128<T> left, Vector128<T> right) => LessThanOrEqualAll(left, right);
        [Intrinsic] public static bool LessThanOrEqualAny<T>(Vector128<T> left, Vector128<T> right) => LessThanOrEqualAny(left, right);
        public static Vector128<T> IsZero<T>(Vector128<T> vector) => Equals(vector, Vector128<T>.Zero);
        public static Vector128<T> IsNaN<T>(Vector128<T> vector) => ~Equals(vector, vector);
        public static bool All<T>(Vector128<T> vector, T value) => vector == Create(value);
        public static bool Any<T>(Vector128<T> vector, T value) => EqualsAny(vector, Create(value));
        public static bool None<T>(Vector128<T> vector, T value) => !EqualsAny(vector, Create(value));
        public static bool AllWhereAllBitsSet<T>(Vector128<T> vector) => vector.AsInt32() == Vector128<int>.AllBitsSet;
        public static bool AnyWhereAllBitsSet<T>(Vector128<T> vector) => SetLanes(vector) != 0;
        public static bool NoneWhereAllBitsSet<T>(Vector128<T> vector) => SetLanes(vector) == 0;
        public static int Count<T>(Vector128<T> vector, T value) => BitOperations.PopCount(Matches(vector, value));
        public static int CountWhereAllBitsSet<T>(Vector128<T> vector) => BitOperations.PopCount(SetLanes(vector));
        public static int IndexOf<T>(Vector128<T> vector, T value) => First(Matches(vector, value));
        public static int IndexOfWhereAllBitsSet<T>(Vector128<T> vector) => First(SetLanes(vector));
        public static int LastIndexOf<T>(Vector128<T> vector, T value) => 31 - BitOperations.LeadingZeroCount(Matches(vector, value));
        public static int LastIndexOfWhereAllBitsSet<T>(Vector128<T> vector) => 31 - BitOperations.LeadingZeroCount(SetLanes(vector));

        private static uint Matches<T>(Vector128<T> vector, T value) => Equals(vector, Create(value)).ExtractMostSignificantBits();

        // One bit for each lane whose bits are all set. A lane of a float with all its bits set is not a number, and equals nothing.
        private static unsafe uint SetLanes<T>(Vector128<T> vector)
        {
            if (sizeof(T) == 1) return Matches(vector.AsSByte(), (sbyte)-1);
            if (sizeof(T) == 2) return Matches(vector.AsInt16(), (short)-1);
            if (sizeof(T) == 4) return Matches(vector.AsInt32(), -1);
            return Matches(vector.AsInt64(), -1L);
        }

        private static int First(uint lanes) => lanes == 0 ? -1 : BitOperations.TrailingZeroCount(lanes);
    }
}
