// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    // What the local time preflight found: the local zone (its id and data; no id when local time is UTC, no data for
    // UTC's aliases), and the program's time zone asset, which lookups open on first use.
    internal sealed class TimeZoneCatalogSnapshot
    {
        internal TimeZoneCatalogSnapshot(
            string? localId,
            TimeZoneDefinition? localDefinition,
            ITimeZoneAssetSource assets)
        {
            if (localId == null && localDefinition != null)
            {
                throw new ArgumentException();
            }

            LocalId = localId;
            LocalDefinition = localDefinition;
            Assets = assets ?? throw new ArgumentNullException();
        }

        internal string? LocalId { get; }

        internal TimeZoneDefinition? LocalDefinition { get; }

        internal ITimeZoneAssetSource Assets { get; }
    }
}
