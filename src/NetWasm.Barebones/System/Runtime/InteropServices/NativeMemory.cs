// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// An extern member without an attribute is one nwc implements.
#pragma warning disable CS0626
namespace System.Runtime.InteropServices
{
    // The program's malloc and free: its own, a linked library's, or the ones NetWasm brings.
    public static unsafe class NativeMemory
    {
        public static void* Alloc(nuint byteCount) => Allocate(byteCount);

        public static void Free(void* ptr) => Release(ptr);

        public static void Clear(void* ptr, nuint byteCount) => Fill(ptr, byteCount, 0);

        public static extern void Fill(void* ptr, nuint byteCount, byte value);

        // The two may overlap.
        public static extern void Copy(void* source, void* destination, nuint byteCount);

        [DllImport("NetWasm.Allocator", EntryPoint = "malloc")]
        private static extern void* Allocate(nuint size);

        [DllImport("NetWasm.Allocator", EntryPoint = "free")]
        private static extern void Release(void* memory);
    }
}
