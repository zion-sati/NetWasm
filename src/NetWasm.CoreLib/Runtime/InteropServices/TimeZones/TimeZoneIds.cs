// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    internal static class TimeZoneIds
    {
        // The zoneinfo files of UTC and its aliases, which desktop .NET reads as UTC under their own ids (upstream's
        // IsUtcAlias), so finding them needs no time zone data. Names match exactly, as desktop .NET opens them on a
        // case-sensitive file system.
        internal static bool IsUtcFile(string id) =>
            id is "Etc/UTC" or "Etc/UCT" or "Etc/Universal" or "Etc/Zulu" or "UCT" or "UTC" or "Universal" or "Zulu";
    }
}
