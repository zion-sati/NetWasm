// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    // Rounding to a number of digits works on the number's decimal text.
    internal static partial class Number
    {
        internal static bool TryRoundToDecimalDigitsFast<T>(T value, int digits, MidpointRounding mode, out T rounded)
        {
            rounded = default;
            return NetWasm.Unsupported.Digits() == 0;
        }

        internal static T RoundToDecimalDigits<T>(T value, int digits, MidpointRounding mode) => value;
    }
}
