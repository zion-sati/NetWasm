// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Buffers.Text
{
    internal static class FormattingHelpers
    {
        internal static int CountDigits(uint value)
        {
            int digits = 1;
            for (; value >= 10; value /= 10) digits++;
            return digits;
        }

        internal static int CountDecimalTrailingZeros(uint value, out uint valueWithoutTrailingZeros)
        {
            int zeros = 0;
            for (; value % 10 == 0 && value != 0; value /= 10) zeros++;
            valueWithoutTrailingZeros = value;
            return zeros;
        }
    }
}
