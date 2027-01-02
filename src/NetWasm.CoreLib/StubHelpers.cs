// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Portions adapted from dotnet/runtime System.Private.CoreLib StubHelpers at
// commit deae2e32bf0e018e09d64597b7c59b62b73bb3ce, and its array marshalers at 11.0.1.
// The upstream implementation is licensed under the MIT license.

using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

// The helpers the compiler's P/Invoke marshalling stubs call, as desktop .NET's IL stubs call them: a SafeHandle
// argument is borrowed for the call and released after it, an ANSI char converts as AnsiCharMarshaler converts it, a
// StringBuilder passes a buffer of its capacity, and an array whose elements convert passes a converted copy.
// ANSI is UTF-8 here, as on every Unix, where the best-fit and unmappable-character settings change nothing, so the
// marshalers do not take them.
namespace System.StubHelpers
{
    internal static class AnsiCharMarshaler
    {
        // The first byte of the character's ANSI encoding, UTF-8 on Unix.
        internal static unsafe byte ConvertToNative(char managedChar, bool fBestFit, bool fThrowOnUnmappableChar)
        {
            int cbAllocLength = (1 + 1) * Marshal.SystemMaxDBCSCharSize;
            Debug.Assert(cbAllocLength <= 512); // Some arbitrary upper limit, in most cases SystemMaxDBCSCharSize is expected to be 1 or 2.
            byte* bufferPtr = stackalloc byte[cbAllocLength];

            int cbLength = Marshal.StringToAnsiString(managedChar.ToString(), bufferPtr, cbAllocLength, fBestFit, fThrowOnUnmappableChar);

            Debug.Assert(cbLength > 0, "Zero bytes returned from DoAnsiConversion in AnsiCharMarshaler.ConvertToNative");
            return bufferPtr[0];
        }

        // The character the byte decodes to.
        internal static char ConvertToManaged(byte nativeChar)
        {
            var bytes = new ReadOnlySpan<byte>(in nativeChar);
            string str = Encoding.Default.GetString(bytes);
            return str[0];
        }
    }

    // The buffer a StringBuilder argument passes, as desktop .NET's IL stub makes it: its capacity and a terminator, in
    // native memory the stub frees. A builder that goes in fills it; one that only comes out starts it empty.
    internal static class StringBuilderMarshaler
    {
        internal static unsafe IntPtr ConvertToNativeUni(StringBuilder? sb, bool fIn)
        {
            if (sb is null)
            {
                return IntPtr.Zero;
            }

            int capacity = sb.Capacity;
            StubHelpers.CheckStringLength(capacity);
            char* buffer = (char*)Marshal.AllocCoTaskMem(checked((capacity + 2) * sizeof(char)));
            int length = 0;
            if (fIn)
            {
                length = sb.Length;
                sb.InternalCopy((IntPtr)buffer, length);
            }

            buffer[length] = '\0';
            buffer[capacity + 1] = '\0';
            return (IntPtr)buffer;
        }

        internal static unsafe void ConvertToManagedUni(StringBuilder? sb, IntPtr pNative)
        {
            if (pNative != IntPtr.Zero)
            {
                sb!.ReplaceBufferInternal((char*)pNative, string.wcslen((char*)pNative));
            }
        }

        // ANSI and LPUTF8Str: at most three bytes a character.
        internal static unsafe IntPtr ConvertToNativeUtf8(StringBuilder? sb, bool fIn)
        {
            if (sb is null)
            {
                return IntPtr.Zero;
            }

            int capacity = sb.Capacity;
            StubHelpers.CheckStringLength(capacity);
            int terminator = checked((capacity + 1) * Marshal.SystemMaxDBCSCharSize);
            byte* buffer = (byte*)Marshal.AllocCoTaskMem(checked(terminator + 1));
            int length = 0;
            if (fIn)
            {
                length = Encoding.UTF8.GetBytes(sb.ToString(), new Span<byte>(buffer, terminator));
            }

            buffer[length] = 0;
            buffer[terminator] = 0;
            return (IntPtr)buffer;
        }

        internal static unsafe void ConvertToManagedAnsi(StringBuilder? sb, IntPtr pNative)
        {
            if (pNative != IntPtr.Zero)
            {
                sb!.ReplaceBufferAnsiInternal((sbyte*)pNative, string.strlen((byte*)pNative));
            }
        }

        internal static unsafe void ConvertToManagedUtf8(StringBuilder? sb, IntPtr pNative)
        {
            if (pNative != IntPtr.Zero)
            {
                sb!.ReplaceBufferUtf8Internal(new ReadOnlySpan<byte>((void*)pNative, string.strlen((byte*)pNative)));
            }
        }
    }

    internal interface IArrayMarshaler<T, TSelf>
        where TSelf : IArrayMarshaler<T, TSelf>
    {
        static abstract unsafe void ConvertContentsToUnmanaged(Array managedArray, byte* unmanaged, int length);
        static abstract unsafe void ConvertContentsToManaged(Array managedArray, byte* unmanaged, int length);
        static abstract unsafe void FreeContents(byte* unmanaged, int length);
        static abstract unsafe byte* AllocateSpaceForUnmanaged(Array? managedArray);
        static abstract unsafe Array? AllocateSpaceForManaged(byte* unmanaged, int length);
    }

    internal interface IArrayElementMarshaler<T, TSelf> : IArrayMarshaler<T, TSelf>
        where TSelf : IArrayElementMarshaler<T, TSelf>, IArrayMarshaler<T, TSelf>
    {
        static unsafe void IArrayMarshaler<T, TSelf>.ConvertContentsToManaged(Array managedArray, byte* unmanaged, int length)
        {
            Span<T> elements = new(ref Unsafe.As<byte, T>(ref MemoryMarshal.GetArrayDataReference(managedArray)), managedArray.Length);
            for (int i = 0; i < length; i++)
            {
                TSelf.ConvertToManaged(ref elements[i], unmanaged);
                unmanaged += TSelf.UnmanagedSize;
            }
        }

        static unsafe void IArrayMarshaler<T, TSelf>.ConvertContentsToUnmanaged(Array managedArray, byte* unmanaged, int length)
        {
            Span<T> elements = new(ref Unsafe.As<byte, T>(ref MemoryMarshal.GetArrayDataReference(managedArray)), managedArray.Length);
            for (int i = 0; i < length; i++)
            {
                TSelf.ConvertToUnmanaged(ref elements[i], unmanaged);
                unmanaged += TSelf.UnmanagedSize;
            }
        }

        static unsafe void IArrayMarshaler<T, TSelf>.FreeContents(byte* unmanaged, int length)
        {
            for (int i = 0; i < length; i++)
            {
                TSelf.Free(unmanaged);
                unmanaged += TSelf.UnmanagedSize;
            }
        }

        static unsafe byte* IArrayMarshaler<T, TSelf>.AllocateSpaceForUnmanaged(Array? managedArray)
        {
            return StubHelpers.AllocateSpaceForUnmanagedElements(managedArray, TSelf.UnmanagedSize);
        }

        static unsafe Array? IArrayMarshaler<T, TSelf>.AllocateSpaceForManaged(byte* unmanaged, int length)
        {
            if (unmanaged is null)
            {
                return null;
            }
            else
            {
                return new T[length];
            }
        }

        static abstract unsafe void ConvertToUnmanaged(ref T managed, byte* unmanaged);
        static abstract unsafe void ConvertToManaged(ref T managed, byte* unmanaged);
        static abstract unsafe void Free(byte* unmanaged);

        static abstract nuint UnmanagedSize { get; }
    }

    internal sealed class BlittableArrayMarshaler<T> : IArrayMarshaler<T, BlittableArrayMarshaler<T>>
        where T : unmanaged
    {
        static unsafe void IArrayMarshaler<T, BlittableArrayMarshaler<T>>.ConvertContentsToUnmanaged(Array managedArray, byte* unmanaged, int length)
        {
            SpanHelpers.Memmove(ref *unmanaged, ref MemoryMarshal.GetArrayDataReference(managedArray), (nuint)length * (nuint)sizeof(T));
        }

        static unsafe void IArrayMarshaler<T, BlittableArrayMarshaler<T>>.ConvertContentsToManaged(Array managedArray, byte* unmanaged, int length)
        {
            SpanHelpers.Memmove(ref MemoryMarshal.GetArrayDataReference(managedArray), ref *unmanaged, (nuint)length * (nuint)sizeof(T));
        }

        static unsafe void IArrayMarshaler<T, BlittableArrayMarshaler<T>>.FreeContents(byte* unmanaged, int length)
        {
        }

        static unsafe byte* IArrayMarshaler<T, BlittableArrayMarshaler<T>>.AllocateSpaceForUnmanaged(Array? managedArray)
        {
            return StubHelpers.AllocateSpaceForUnmanagedElements(managedArray, (nuint)sizeof(T));
        }

        static unsafe Array? IArrayMarshaler<T, BlittableArrayMarshaler<T>>.AllocateSpaceForManaged(byte* unmanaged, int length)
        {
            if (unmanaged is null)
                return null;

            return new T[length];
        }
    }

    internal sealed class BoolMarshaler<TUnmanaged> : IArrayElementMarshaler<bool, BoolMarshaler<TUnmanaged>> where TUnmanaged : unmanaged, INumberBase<TUnmanaged>
    {
        public static unsafe void ConvertToUnmanaged(ref bool managed, byte* unmanaged)
        {
            TUnmanaged value = managed ? TUnmanaged.One : TUnmanaged.Zero;
            Unsafe.WriteUnaligned(unmanaged, value);
        }

        public static unsafe void ConvertToManaged(ref bool managed, byte* unmanaged)
        {
            TUnmanaged value = Unsafe.ReadUnaligned<TUnmanaged>(unmanaged);
            managed = !value.Equals(TUnmanaged.Zero);
        }

        public static unsafe void Free(byte* unmanaged)
        {
            _ = unmanaged;
            // Nothing to free for boolean values.
        }

        static unsafe nuint IArrayElementMarshaler<bool, BoolMarshaler<TUnmanaged>>.UnmanagedSize => (nuint)sizeof(TUnmanaged);
    }

    internal sealed class LPWSTRMarshaler : IArrayElementMarshaler<string?, LPWSTRMarshaler>
    {
        public static unsafe void ConvertToUnmanaged(ref string? managed, byte* unmanaged)
        {
            *(IntPtr*)unmanaged = Marshal.StringToCoTaskMemUni(managed);
        }

        public static unsafe void ConvertToManaged(ref string? managed, byte* unmanaged)
        {
            IntPtr native = *(IntPtr*)unmanaged;
            if (native == IntPtr.Zero)
            {
                managed = null;
            }
            else
            {
                StubHelpers.CheckStringLength((uint)string.wcslen((char*)native));
                managed = new string((char*)native);
            }
        }

        public static unsafe void Free(byte* unmanaged)
        {
            IntPtr pNativeHome = *(IntPtr*)unmanaged;
            if (pNativeHome != IntPtr.Zero)
            {
                Marshal.FreeCoTaskMem(pNativeHome);
            }
        }

        static unsafe nuint IArrayElementMarshaler<string?, LPWSTRMarshaler>.UnmanagedSize => (nuint)sizeof(IntPtr);
    }

    internal sealed class AnsiCharArrayMarshaler : IArrayMarshaler<char, AnsiCharArrayMarshaler>
    {
        public static unsafe void ConvertContentsToUnmanaged(Array managedArray, byte* unmanaged, int length)
        {
            int byteCapacity = GetNativeBufferSize(length);
            fixed (byte* pCharBytes = &MemoryMarshal.GetArrayDataReference(managedArray))
            {
                char* pChars = (char*)pCharBytes;
                Encoding.UTF8.GetBytes(pChars, length, unmanaged, byteCapacity);
            }
        }

        public static unsafe void ConvertContentsToManaged(Array managedArray, byte* unmanaged, int length)
        {
            // The native byte count is independent of the maximum allocation size used for multibyte expansion.
            fixed (byte* pCharBytes = &MemoryMarshal.GetArrayDataReference(managedArray))
            {
                char* pChars = (char*)pCharBytes;
                Encoding.UTF8.GetChars(unmanaged, length, pChars, length);
            }
        }

        public static unsafe void FreeContents(byte* unmanaged, int length)
        {
        }

        public static unsafe byte* AllocateSpaceForUnmanaged(Array? managedArray)
        {
            if (managedArray is null)
            {
                return null;
            }

            int allocSize = GetNativeBufferSize(managedArray.Length);
            byte* pNative = (byte*)Marshal.AllocCoTaskMem(allocSize);
            NativeMemory.Clear(pNative, (nuint)allocSize);
            return pNative;
        }

        public static unsafe Array? AllocateSpaceForManaged(byte* unmanaged, int length)
        {
            if (unmanaged is null)
            {
                return null;
            }

            return new char[length];
        }

        private static int GetNativeBufferSize(int length)
            => checked(length * Marshal.SystemMaxDBCSCharSize);
    }

    internal sealed class LPSTRArrayElementMarshaler : IArrayElementMarshaler<string?, LPSTRArrayElementMarshaler>
    {
        public static unsafe void ConvertToUnmanaged(ref string? managed, byte* unmanaged)
        {
            *(IntPtr*)unmanaged = Marshal.StringToCoTaskMemUTF8(managed);
        }

        public static unsafe void ConvertToManaged(ref string? managed, byte* unmanaged)
        {
            managed = Marshal.PtrToStringUTF8(*(IntPtr*)unmanaged);
        }

        public static unsafe void Free(byte* unmanaged)
        {
            IntPtr ptr = *(IntPtr*)unmanaged;
            if (ptr != IntPtr.Zero)
            {
                Marshal.FreeCoTaskMem(ptr);
            }
        }

        static unsafe nuint IArrayElementMarshaler<string?, LPSTRArrayElementMarshaler>.UnmanagedSize => (nuint)sizeof(IntPtr);
    }

    internal static class StubHelpers
    {
        // AddRefs the SH and returns the underlying unmanaged handle.
        internal static IntPtr SafeHandleAddRef(SafeHandle pHandle, ref bool success)
        {
            if (pHandle == null)
            {
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.pHandle, ExceptionResource.ArgumentNull_SafeHandle);
            }

            pHandle.DangerousAddRef(ref success);
            return pHandle.DangerousGetHandle();
        }

        // Releases the SH (to be called from finally block).
        internal static void SafeHandleRelease(SafeHandle pHandle)
        {
            if (pHandle == null)
            {
                ThrowHelper.ThrowArgumentNullException(ExceptionArgument.pHandle, ExceptionResource.ArgumentNull_SafeHandle);
            }

            pHandle.DangerousRelease();
        }

        internal static void CheckStringLength(int length)
        {
            CheckStringLength((uint)length);
        }

        internal static void CheckStringLength(uint length)
        {
            if (length > 0x7ffffff0)
            {
                throw new MarshalDirectiveException(Runtime.InteropServices.SR.Marshaler_StringTooLong);
            }
        }

        public static unsafe void ConvertArrayContentsToUnmanaged<T, TMarshaler>(Array managed, byte* pNative, int numElements)
            where TMarshaler : IArrayMarshaler<T, TMarshaler>
        {
            TMarshaler.ConvertContentsToUnmanaged(managed, pNative, numElements);
        }

        public static unsafe void ConvertArrayContentsToManaged<T, TMarshaler>(Array managed, byte* pNative, int numElements)
            where TMarshaler : IArrayMarshaler<T, TMarshaler>
        {
            TMarshaler.ConvertContentsToManaged(managed, pNative, numElements);
        }

        internal static unsafe void FreeArrayContents<T, TMarshaler>(byte* pNative, int length) where TMarshaler : IArrayMarshaler<T, TMarshaler>
        {
            TMarshaler.FreeContents(pNative, length);
        }

        public static unsafe byte* ConvertArraySpaceToNative<T, TMarshaler>(Array? managed)
            where TMarshaler : IArrayMarshaler<T, TMarshaler>
        {
            return TMarshaler.AllocateSpaceForUnmanaged(managed);
        }

        internal static unsafe void ClearArrayNative<T, TMarshaler>(byte* pNativeHome, int cElements)
            where TMarshaler : IArrayMarshaler<T, TMarshaler>
        {
            if (pNativeHome != null)
            {
                FreeArrayContents<T, TMarshaler>(pNativeHome, cElements);
                Marshal.FreeCoTaskMem((IntPtr)pNativeHome);
            }
        }

        // The native memory for an array's elements, zeroed; null for a null array.
        internal static unsafe byte* AllocateSpaceForUnmanagedElements(Array? managedArray, nuint elementSize)
        {
            if (managedArray is null)
            {
                return null;
            }
            else
            {
                const nuint MaxSizeForInterop = 0x7ffffff0u;
                nuint elementCount = (nuint)(uint)managedArray.Length;
                if (elementCount != 0 && elementSize > MaxSizeForInterop / elementCount)
                    throw new ArgumentException(Runtime.InteropServices.SR.Argument_StructArrayTooLarge);
                nuint nativeBytes = elementCount * elementSize;
                byte* pNative = (byte*)Marshal.AllocCoTaskMem((int)nativeBytes);
                NativeMemory.Clear(pNative, nativeBytes);
                return pNative;
            }
        }
    }
}
