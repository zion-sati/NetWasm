// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    // A double or a float as an integer times a power of two.
    internal readonly struct FloatingParts
    {
        internal readonly ulong Mantissa;
        internal readonly int Exponent;
        internal readonly bool IsNegative;
        internal readonly bool IsFinite;

        // The next smaller number is only half as far away as the next larger one.
        internal readonly bool HasCloserLowerNeighbor;

        internal FloatingParts(double value) : this(BitConverter.DoubleToUInt64Bits(value), 52, 0x7FF, double.IsNegative(value)) { }

        internal FloatingParts(float value) : this(BitConverter.SingleToUInt32Bits(value), 23, 0xFF, float.IsNegative(value)) { }

        private FloatingParts(ulong bits, int fractionBits, int highestExponent, bool negative)
        {
            int exponent = (int)(bits >> fractionBits) & highestExponent;
            ulong hidden = 1UL << fractionBits;
            Mantissa = bits & hidden - 1;
            IsNegative = negative;
            IsFinite = exponent != highestExponent;
            HasCloserLowerNeighbor = Mantissa == 0 && exponent != 0;
            if (exponent != 0) Mantissa |= hidden;
            Exponent = Math.Max(exponent, 1) - (highestExponent >> 1) - fractionBits;
        }

        internal bool IsNan => !IsFinite && !HasCloserLowerNeighbor;
    }
}
