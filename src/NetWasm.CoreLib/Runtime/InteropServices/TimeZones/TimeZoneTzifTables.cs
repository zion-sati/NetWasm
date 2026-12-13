// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    // The tables of a TZif file's 64-bit data block, as upstream's TZif_ParseRaw returns them: the transition times
    // (seconds since 1970), each transition's local time type, the types, the abbreviation characters and the footer.
    internal sealed class TimeZoneTzifTables
    {
        internal TimeZoneTzifTables(
            long[] transitionTimes,
            byte[] transitionTypes,
            TimeZoneLocalTimeType[] types,
            string abbreviations,
            string? footer)
        {
            TransitionTimes = transitionTimes ?? throw new ArgumentNullException();
            TransitionTypes = transitionTypes ?? throw new ArgumentNullException();
            Types = types ?? throw new ArgumentNullException();
            Abbreviations = abbreviations ?? throw new ArgumentNullException();
            Footer = footer;
        }

        internal long[] TransitionTimes { get; }

        internal byte[] TransitionTypes { get; }

        internal TimeZoneLocalTimeType[] Types { get; }

        internal string Abbreviations { get; }

        internal string? Footer { get; }
    }
}
