// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System
{
    public readonly partial struct DateTime
    {
        internal static bool SystemSupportsLeapSeconds => false;
        internal static bool IsValidTimeWithLeapSeconds(DateTime value) => false;
        private static DateTime FromFileTimeLeapSecondsAware(ulong fileTime) => default;
        private static ulong ToFileTimeLeapSecondsAware(long ticks) => default;
    }
}
