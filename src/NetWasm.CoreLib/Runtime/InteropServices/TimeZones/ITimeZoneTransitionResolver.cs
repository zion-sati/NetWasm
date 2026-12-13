// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    internal interface ITimeZoneTransitionResolver
    {
        LocalTimeOffset Resolve(
            TimeZoneDefinition zone,
            long ticks,
            LocalTimeBasis basis);

        // Whether a local time is ambiguous, and its two offsets (seconds), the lower one first.
        bool TryGetAmbiguousOffsets(
            TimeZoneDefinition zone,
            long localTicks,
            out int lowerOffsetSeconds,
            out int higherOffsetSeconds);
    }
}
