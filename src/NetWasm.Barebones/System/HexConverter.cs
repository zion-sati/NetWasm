// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Runtime.Intrinsics;

namespace System
{
    // Digits in hexadecimal, for the files shared with NetWasm.CoreLib, whose own methods are faster and larger.
    internal static class HexConverter
    {
        internal static char ToCharLower(int value)
        {
            value &= 0xF;
            return (char)(value < 10 ? '0' + value : 'a' - 10 + value);
        }

        // 0xFF when it is not a digit.
        internal static int FromChar(int character)
        {
            uint digit = Number.Digit(character);
            return digit < 16 ? (int)digit : 0xFF;
        }

        // -1 when one of them is not a digit.
        internal static int FromChars(uint upper, uint lower)
        {
            uint first = Number.Digit((int)upper);
            uint second = Number.Digit((int)lower);
            return (first | second) < 16 ? (int)(first << 4 | second) : -1;
        }

        // The digits of the first eight bytes, and those of the others. `hexMap` has the 16 digits.
        internal static (Vector128<byte>, Vector128<byte>) AsciiToHexVector128(Vector128<byte> src, Vector128<byte> hexMap)
        {
            Vector128<byte> upper = Vector128.ShiftRightLogical(src, 4);
            Vector128<byte> lower = src & Vector128.Create((byte)0xF);
            return (Vector128.Shuffle(hexMap, Vector128.ZipLower(upper, lower)), Vector128.Shuffle(hexMap, Vector128.ZipUpper(upper, lower)));
        }
    }
}
