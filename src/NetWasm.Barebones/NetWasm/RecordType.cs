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
        // Code that asks the answer for its type, or calls a method on it, reads an object's type here. 0 is none.
        private static nint s_place;

        internal static Type Get()
        {
            fixed (nint* place = &s_place)
            {
                nint* address = place;
                return *(Type*)&address;
            }
        }
    }
}
