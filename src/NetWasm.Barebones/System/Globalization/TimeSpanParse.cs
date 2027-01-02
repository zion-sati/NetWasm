// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Globalization
{
    internal static partial class TimeSpanParse
    {
        // What the parser of the constant format reports. A reason would only be for a message.
        private ref struct TimeSpanResult
        {
            internal TimeSpan parsedTimeSpan;

            internal bool SetOverflowFailure() => false;
            internal bool SetBadTimeSpanFailure() => false;
        }

        internal static bool TryParse(ReadOnlySpan<char> input, out TimeSpan result)
        {
            TimeSpanResult parsed = default;
            bool valid = TryParseTimeSpanConstant(input, ref parsed);
            result = parsed.parsedTimeSpan;
            return valid;
        }
    }
}
