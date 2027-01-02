// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// An extern member without an attribute is one nwc implements.
#pragma warning disable CS0626
namespace System.Runtime.CompilerServices
{
    public static unsafe class Unsafe
    {
        public static extern ref T Add<T>(ref T source, int elementOffset);
        public static extern ref T Add<T>(ref T source, nint elementOffset);

        public static extern ref T AddByteOffset<T>(ref T source, nint byteOffset);

        public static extern ref TTo As<TFrom, TTo>(ref TFrom source);

        public static extern ref T AsRef<T>(ref readonly T source);
        public static extern ref T AsRef<T>(void* source);

        public static void* AsPointer<T>(ref readonly T value)
        {
            fixed (T* address = &value) return address;
        }

        public static TTo BitCast<TFrom, TTo>(TFrom source)
        {
            if (sizeof(TFrom) != sizeof(TTo)) TrapRuntime.Trap();
            return *(TTo*)&source;
        }

        public static T ReadUnaligned<T>(ref readonly byte source)
        {
            fixed (byte* address = &source) return ReadUnaligned<T>(address);
        }

        public static T ReadUnaligned<T>(void* source) => *(T*)source;

        public static void WriteUnaligned<T>(ref byte destination, T value)
        {
            fixed (byte* address = &destination) WriteUnaligned(address, value);
        }

        public static void WriteUnaligned<T>(void* destination, T value) => *(T*)destination = value;

        public static int SizeOf<T>() => sizeof(T);

        // nwc gives it a body that does nothing.
        public static void SkipInit<T>(out T value) => value = default;

        public static extern ref T NullRef<T>();

        public static bool IsNullRef<T>(ref readonly T source)
        {
            fixed (T* address = &source) return address == null;
        }

        public static bool AreSame<T>(ref readonly T left, ref readonly T right)
        {
            fixed (T* first = &left, second = &right) return first == second;
        }
    }
}
