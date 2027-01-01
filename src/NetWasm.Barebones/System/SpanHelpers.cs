// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;

namespace System
{
    // The loops of spans, in as little code as they take.
    internal static unsafe partial class SpanHelpers
    {
        internal static void ClearWithoutReferences(ref byte destination, nuint byteCount)
        {
            fixed (byte* start = &destination) NativeMemory.Fill(start, byteCount, 0);
        }

        internal static void ClearWithReferences(ref nint destination, nuint count)
        {
            fixed (nint* start = &destination) NativeMemory.Fill(start, count * (nuint)sizeof(nint), 0);
        }

        internal static void Fill<T>(ref T destination, nuint count, T value)
        {
            fixed (T* start = &destination)
            {
                if (sizeof(T) == 1)
                {
                    NativeMemory.Fill(start, count, *(byte*)&value);
                    return;
                }
                for (nuint index = 0; index < count; index++) start[index] = value;
            }
        }
    }

    internal static unsafe class Buffer
    {
        // The two may overlap.
        internal static void Memmove<T>(ref T destination, ref T source, nuint count)
        {
            fixed (T* to = &destination, from = &source) NativeMemory.Copy(from, to, count * (nuint)sizeof(T));
        }
    }
}
