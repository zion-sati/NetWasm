// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Generic;
using System.Numerics;

namespace System
{
    // One hash code of several values. .NET starts from a number that is another one in each run, so no program can depend on the result.
    public struct HashCode
    {
        private uint _hash;

        public static int Combine<T1>(T1 value1)
        {
            HashCode code = default;
            code.Add(value1);
            return code.ToHashCode();
        }

        public static int Combine<T1, T2>(T1 value1, T2 value2)
        {
            HashCode code = default;
            code.Add(value1);
            code.Add(value2);
            return code.ToHashCode();
        }

        public static int Combine<T1, T2, T3>(T1 value1, T2 value2, T3 value3)
        {
            HashCode code = default;
            code.Add(value1);
            code.Add(value2);
            code.Add(value3);
            return code.ToHashCode();
        }

        public static int Combine<T1, T2, T3, T4>(T1 value1, T2 value2, T3 value3, T4 value4)
        {
            HashCode code = default;
            code.Add(value1);
            code.Add(value2);
            code.Add(value3);
            code.Add(value4);
            return code.ToHashCode();
        }

        public static int Combine<T1, T2, T3, T4, T5>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5)
        {
            HashCode code = default;
            code.Add(value1);
            code.Add(value2);
            code.Add(value3);
            code.Add(value4);
            code.Add(value5);
            return code.ToHashCode();
        }

        public static int Combine<T1, T2, T3, T4, T5, T6>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6)
        {
            HashCode code = default;
            code.Add(value1);
            code.Add(value2);
            code.Add(value3);
            code.Add(value4);
            code.Add(value5);
            code.Add(value6);
            return code.ToHashCode();
        }

        public static int Combine<T1, T2, T3, T4, T5, T6, T7>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7)
        {
            HashCode code = default;
            code.Add(value1);
            code.Add(value2);
            code.Add(value3);
            code.Add(value4);
            code.Add(value5);
            code.Add(value6);
            code.Add(value7);
            return code.ToHashCode();
        }

        public static int Combine<T1, T2, T3, T4, T5, T6, T7, T8>(T1 value1, T2 value2, T3 value3, T4 value4, T5 value5, T6 value6, T7 value7, T8 value8)
        {
            HashCode code = default;
            code.Add(value1);
            code.Add(value2);
            code.Add(value3);
            code.Add(value4);
            code.Add(value5);
            code.Add(value6);
            code.Add(value7);
            code.Add(value8);
            return code.ToHashCode();
        }

        public void Add<T>(T value) => Mix(EqualityComparer<T>.Default.GetHashCode(value));

        public void Add<T>(T value, IEqualityComparer<T> comparer)
        {
            if (comparer == null) Add(value); else Mix(value == null ? 0 : comparer.GetHashCode(value));
        }

        public void AddBytes(ReadOnlySpan<byte> value)
        {
            foreach (byte part in value) Mix(part);
        }

        public readonly int ToHashCode() => (int)(_hash ^ _hash >> 15);

        private void Mix(int part) => _hash = (BitOperations.RotateLeft(_hash, 5) ^ (uint)part) * 0x9E3779B1;
    }
}
