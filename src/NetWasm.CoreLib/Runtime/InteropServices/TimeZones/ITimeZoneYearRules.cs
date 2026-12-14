// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    // Rules that repeat by year and carry a zone where its own transitions do not: a TZif footer's rule after the last
    // transition, or a custom zone's adjustment rules. They give the zone around a year when an instant needs it, rather
    // than expanded over every year to 9999.
    internal interface ITimeZoneYearRules
    {
        // The first instant (seconds, UTC or local) the rules answer for; the zone's own transitions answer before it.
        long Start { get; }

        // The zone around a year: its transitions from before the year to after it, with the state before them.
        TimeZoneDefinition CreateWindow(int year);
    }
}
