// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Numerics;
using System.Runtime.CompilerServices;

namespace System
{
    // A whole number of a fixed count of 32-bit words, the lowest first, in the caller's memory. Its users know that nothing overflows.
    internal readonly unsafe struct WordInteger
    {
        private readonly uint* _words;
        private readonly int _count;

        internal WordInteger(uint* words, int count)
        {
            _words = words;
            _count = count;
        }

        internal bool IsZero
        {
            get
            {
                uint all = 0;
                for (int index = 0; index < _count; index++) all |= _words[index];
                return all == 0;
            }
        }

        internal int BitLength
        {
            get
            {
                int index = _count - 1;
                while (index >= 0 && _words[index] == 0) index--;
                return index < 0 ? 0 : index * 32 + 32 - BitOperations.LeadingZeroCount(_words[index]);
            }
        }

        internal void ShiftLeft(int bits)
        {
            for (; bits > 31; bits -= 31) Multiply(1U << 31);
            Multiply(1U << bits);
        }

        // The quotient, which has at most `bits` bits. This becomes the remainder, and both numbers end 2 to the power of `bits` larger.
        internal ulong DivideBy(WordInteger divisor, int bits)
        {
            divisor.ShiftLeft(bits);
            ulong quotient = 0;
            for (; bits > 0; bits--)
            {
                Multiply(2);
                quotient <<= 1;
                if (CompareTo(divisor) < 0) continue;
                Subtract(divisor);
                quotient++;
            }
            return quotient;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Set(ulong value, int shift)
        {
            for (int index = 0; index < _count; index++)
            {
                int place = index * 32 - shift;
                _words[index] = place <= -64 || place >= 64 ? 0 : (uint)(place < 0 ? value << -place : value >> place);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Multiply(uint factor, uint carriedIn = 0)
        {
            ulong carry = carriedIn;
            for (int index = 0; index < _count; index++)
            {
                carry += (ulong)_words[index] * factor;
                _words[index] = (uint)carry;
                carry >>= 32;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void SetSum(WordInteger left, WordInteger right, int rightFactor)
        {
            ulong carry = 0;
            for (int index = 0; index < _count; index++)
            {
                carry += left._words[index] + (ulong)right._words[index] * (uint)rightFactor;
                _words[index] = (uint)carry;
                carry >>= 32;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Subtract(WordInteger other)
        {
            long carry = 0;
            for (int index = 0; index < _count; index++)
            {
                carry += (long)_words[index] - other._words[index];
                _words[index] = (uint)carry;
                carry >>= 32;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal int CompareTo(WordInteger other)
        {
            for (int index = _count - 1; index >= 0; index--)
            {
                if (_words[index] != other._words[index]) return _words[index] < other._words[index] ? -1 : 1;
            }
            return 0;
        }
    }
}
