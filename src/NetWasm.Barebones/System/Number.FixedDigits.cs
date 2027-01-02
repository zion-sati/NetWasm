// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    // Numbers of a known length, as dates have them. .NET's own code for it has tables of 600 bytes.
    internal static unsafe partial class Number
    {
        internal static void WriteTwoDigits<TChar>(uint value, TChar* ptr) where TChar : unmanaged, IUtfChar<TChar> => WriteDigits(value, ptr, 2);
        internal static void WriteFourDigits<TChar>(uint value, TChar* ptr) where TChar : unmanaged, IUtfChar<TChar> => WriteDigits(value, ptr, 4);

        internal static void WriteDigits<TChar>(uint value, TChar* ptr, int count) where TChar : unmanaged, IUtfChar<TChar>
        {
            while (--count >= 0)
            {
                ptr[count] = TChar.CastFrom('0' + value % 10);
                value /= 10;
            }
        }
    }
}
