// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// From dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce
// src/libraries/System.Private.CoreLib/src/System/Random.Net5CompatImpl.cs and Random.cs. The generator's state is in the object itself
// instead of an array of its own, so that Delete frees all of it. There is no generator without a seed, because a program that imports
// nothing has nowhere to take one from.

namespace System
{
    public unsafe class Random
    {
        private const int StateLength = 56;

        private struct State { internal fixed int Values[StateLength]; }

        private State _state;
        private int _next;
        private int _nextp;

        public Random(int Seed)
        {
            int mj = 161803398 - (Seed == int.MinValue ? int.MaxValue : Math.Abs(Seed)); // magic number based on Phi (golden ratio)
            _state.Values[55] = mj;
            int mk = 1;
            int ii = 0;
            for (int i = 1; i < 55; i++)
            {
                // The range [1..55] is special (Knuth) and so we're wasting the 0'th position.
                if ((ii += 21) >= 55) ii -= 55;
                _state.Values[ii] = mk;
                mk = mj - mk;
                if (mk < 0) mk += int.MaxValue;
                mj = _state.Values[ii];
            }
            for (int k = 1; k < 5; k++)
            {
                for (int i = 1; i < StateLength; i++)
                {
                    int n = i + 30;
                    if (n >= 55) n -= 55;
                    int value = _state.Values[i] - _state.Values[1 + n];
                    _state.Values[i] = value < 0 ? value + int.MaxValue : value;
                }
            }
            _next = 0;
            _nextp = 21;
        }

        public virtual int Next()
        {
            if (++_next >= StateLength) _next = 1;
            if (++_nextp >= StateLength) _nextp = 1;
            int value = _state.Values[_next] - _state.Values[_nextp];
            if (value == int.MaxValue) value--;
            if (value < 0) value += int.MaxValue;
            _state.Values[_next] = value;
            return value;
        }

        public virtual int Next(int maxValue)
        {
            if (maxValue < 0) TrapRuntime.Trap();
            return (int)(Sample() * maxValue);
        }

        public virtual int Next(int minValue, int maxValue)
        {
            if (minValue > maxValue) TrapRuntime.Trap();
            long range = (long)maxValue - minValue;
            return range <= int.MaxValue
                ? (int)(Sample() * range) + minValue
                : (int)((long)(GetSampleForLargeRange() * range) + minValue);
        }

        public virtual long NextInt64()
        {
            ulong result;
            do result = NextUInt64() >> 1;
            while (result == long.MaxValue);
            return (long)result;
        }

        public virtual long NextInt64(long maxValue) => NextInt64(0, maxValue);

        public virtual long NextInt64(long minValue, long maxValue)
        {
            if (minValue > maxValue) TrapRuntime.Trap();
            ulong range = (ulong)(maxValue - minValue);
            if (range <= 1) return minValue;

            // Values of as many bits as the range takes, until one is within it.
            int unused = Numerics.BitOperations.LeadingZeroCount(range - 1);
            ulong result;
            do result = NextUInt64() >> unused;
            while (result >= range);
            return (long)result + minValue;
        }

        public virtual double NextDouble() => Sample();

        public virtual float NextSingle()
        {
            float result;
            do result = (float)Sample();
            while (result >= 1.0f); // rare but possible due to rounding
            return result;
        }

        public virtual void NextBytes(byte[] buffer) => NextBytes((Span<byte>)buffer);

        public virtual void NextBytes(Span<byte> buffer)
        {
            for (int i = 0; i < buffer.Length; i++) buffer[i] = (byte)Next();
        }

        public void Shuffle<T>(T[] values) => Shuffle((Span<T>)values);

        public void Shuffle<T>(Span<T> values)
        {
            for (int i = 0; i < values.Length - 1; i++)
            {
                int j = Next(i, values.Length);
                if (j != i) (values[i], values[j]) = (values[j], values[i]);
            }
        }

        protected virtual double Sample() => Next() * (1.0 / int.MaxValue);

        private double GetSampleForLargeRange()
        {
            // Sample would only give even numbers for the range [int.MinValue..int.MaxValue).
            int result = Next();
            if (Next() % 2 == 0) result = -result;
            double d = result;
            d += int.MaxValue - 1; // get a number in range [0..2*int.MaxValue-1)
            return d / (2u * int.MaxValue - 1);
        }

        private ulong NextUInt64() =>
            (uint)Next(1 << 22) | (ulong)(uint)Next(1 << 22) << 22 | (ulong)(uint)Next(1 << 20) << 44;
    }
}
