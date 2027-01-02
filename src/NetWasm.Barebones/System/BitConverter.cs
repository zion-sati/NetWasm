// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    // The conversions between a number and its bits. .NET's other members make arrays, or are for types this library lacks.
    public static class BitConverter
    {
        public static bool IsLittleEndian => true;

        // nwc implements these four.
#pragma warning disable CS0626
        public static extern int SingleToInt32Bits(float value);
        public static extern float Int32BitsToSingle(int value);
        public static extern long DoubleToInt64Bits(double value);
        public static extern double Int64BitsToDouble(long value);
#pragma warning restore CS0626

        public static uint SingleToUInt32Bits(float value) => (uint)SingleToInt32Bits(value);
        public static float UInt32BitsToSingle(uint value) => Int32BitsToSingle((int)value);
        public static ulong DoubleToUInt64Bits(double value) => (ulong)DoubleToInt64Bits(value);
        public static double UInt64BitsToDouble(ulong value) => Int64BitsToDouble((long)value);
    }
}
