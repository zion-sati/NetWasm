// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;

// A pointer read as a reference.
namespace NetWasm
{
    // What a record of type T compares with another's to know that both have the same type: an address that no other type has. nwc
    // calls it where C# asks for typeof(T).
    internal static unsafe class RecordType<T>
    {
        private static byte s_place;

        internal static Type Get()
        {
            fixed (byte* place = &s_place)
            {
                byte* address = place;
                return *(Type*)&address;
            }
        }
    }
}
