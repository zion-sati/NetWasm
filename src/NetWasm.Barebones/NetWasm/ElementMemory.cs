// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Runtime.InteropServices;

namespace NetWasm
{
    // The memory that a collection keeps its elements in.
    internal static unsafe class ElementMemory
    {
        internal static T* Allocate<T>(int count) => (T*)Allocate(count, (nuint)sizeof(T));

        // What the memory holds is not set. The program stops when there is not enough.
        internal static void* Allocate(int count, nuint elementSize)
        {
            var memory = NativeMemory.Alloc(checked((nuint)(uint)count * elementSize));
            if (memory == null) TrapRuntime.Trap();
            return memory;
        }

        // The two may overlap.
        internal static void Copy<T>(T* source, T* destination, int count) =>
            NativeMemory.Copy(source, destination, (nuint)count * (nuint)sizeof(T));

        // The capacity to grow to, for a number of elements that the wanted one may be too small for, or too large for any memory.
        internal static int Capacity(uint wanted, int needed) => (int)Math.Max(Math.Min(wanted, int.MaxValue), (uint)needed);
    }
}
