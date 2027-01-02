// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace NetWasm
{
    // What C++'s delete does, for an object the program made with new.
    public static unsafe class Memory
    {
        // Runs the object's destructor and its bases', then frees its memory. A null does nothing. Any use of the object afterwards
        // is undefined, a second Delete included. The program stops at a string literal, which is no memory of its own.
        public static void Delete<T>(this T value) where T : class => DeleteObject(value);

        private static void DeleteObject(object value)
        {
            if (value == null) return;
            var address = *(void**)&value;
            if (string.IsLiteral(address)) TrapRuntime.Trap();
            var finished = false;
            try
            {
                Finalize(value);
                finished = true;
            }
            finally
            {
                // Something the destructor called threw: the object is half gone.
                if (!finished) TrapRuntime.Trap();
            }
            NativeMemory.Free(address);
        }

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Finalize")]
        private static extern void Finalize(object value);
    }
}
