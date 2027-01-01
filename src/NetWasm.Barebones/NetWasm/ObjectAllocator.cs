// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Runtime.InteropServices;

namespace NetWasm
{
    // What new calls. Each method returns an object whose fields are zero, or stops the program.
    internal static unsafe class ObjectAllocator
    {
        private static void* AllocateObject(nuint size, int typeId)
        {
            var value = Allocate(size);
            *(int*)value = typeId;
            return value;
        }

        // Memory starts with the length only after a type id that takes an address.
        private struct ArrayHeader
        {
            public nuint TypeId;
            public int Length;
            public void* Elements;
            public int ElementTypeId;
        }

        private static void* AllocateArray(int length, nuint elementSize, int typeId, int elementTypeId)
        {
            var array = (ArrayHeader*)Allocate(checked((nuint)length * elementSize + (nuint)sizeof(ArrayHeader)));
            array->TypeId = (nuint)typeId;
            array->Length = length;
            array->Elements = array + 1;
            array->ElementTypeId = elementTypeId;
            return array;
        }

        // As long as the literal "" but for its characters, whose type it has.
        internal static string AllocateString(int length)
        {
            CheckStringLength(length);
            return WriteString((byte*)Allocate(StringSize(length)), length);
        }

        // .NET makes no longer one, and the size of this one fits an address.
        internal static void CheckStringLength(int length)
        {
            if ((uint)length > 0x3FFFFFDF) TrapRuntime.Trap();
        }

        // With the zero after the characters. Those start after the size of a string of -1.
        internal static nuint StringSize(int length) =>
            (nuint)System.Runtime.CompilerServices.RuntimeHelpers.OffsetToStringData + (nuint)(uint)(length + 1) * sizeof(char);

        // Everything but the characters.
        internal static string WriteString(byte* text, int length)
        {
            var literal = "";
            *(void**)text = null;
            *(int*)text = **(int**)&literal;
            *(int*)(text + sizeof(void*)) = length;
            *(char*)(text + StringSize(length - 1)) = '\0';
            return *(string*)&text;
        }

        private static void* Allocate(nuint size)
        {
            var memory = NativeMemory.Alloc(size);
            if (memory == null) TrapRuntime.Trap();
            NativeMemory.Clear(memory, size);
            return memory;
        }
    }
}
