// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text.Unicode;

namespace System.Runtime.InteropServices
{
    // The UTF-8 copy of a string that crosses to native code, and the string of one that comes back, as Marshal's members of the
    // same names make them. Those convert through Encoding.UTF8, which brings its fallbacks, their messages and a type's name to
    // every program that passes native code a string; an invalid sequence becomes U+FFFD here too.
    internal static unsafe class NativeUtf8String
    {
        private const int MaxBytesPerChar = 3;

        internal static IntPtr StringToCoTaskMemUTF8(string? s)
        {
            if (s is null)
            {
                return IntPtr.Zero;
            }

            // Encoding.UTF8.GetMaxByteCount's limit and message.
            if (s.Length > (int.MaxValue / MaxBytesPerChar) - 1)
            {
                throw new ArgumentOutOfRangeException("charCount", Text.SR.ArgumentOutOfRange_GetByteCountOverflow);
            }

            int capacity = (s.Length + 1) * MaxBytesPerChar;
            byte* native = (byte*)Marshal.AllocCoTaskMem(capacity + 1);
            Utf8.FromUtf16(s, new Span<byte>(native, capacity), out _, out int written);
            native[written] = 0;
            return (IntPtr)native;
        }

        internal static string? PtrToStringUTF8(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero)
            {
                return null;
            }

            byte* native = (byte*)ptr;
            int length = string.strlen(native);
            if (length == 0)
            {
                return string.Empty;
            }

            byte* invalid = Utf8Utility.GetPointerToFirstInvalidByte(native, length, out int adjustment, out _);
            if (invalid != native + length)
            {
                return Repair(new ReadOnlySpan<byte>(native, length));
            }

            string result = string.FastAllocateString(length + adjustment);
            Utf8.ToUtf16(new ReadOnlySpan<byte>(native, length), new Span<char>(ref result.GetRawStringData(), result.Length), out _, out _);
            return result;
        }

        // Each byte becomes at most one character, and each invalid sequence one U+FFFD.
        private static string Repair(ReadOnlySpan<byte> native)
        {
            char[] characters = new char[native.Length];
            Utf8.ToUtf16(native, characters, out _, out int written);
            return new string(characters, 0, written);
        }
    }
}
