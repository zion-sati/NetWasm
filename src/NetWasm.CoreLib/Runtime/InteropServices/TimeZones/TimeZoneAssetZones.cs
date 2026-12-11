// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    // An opened time zone asset and the reader of its zones.
    internal sealed class TimeZoneAssetZones(
        TimeZoneAsset asset,
        ITimeZoneDefinitionResolver definitions)
    {
        internal TimeZoneAsset Asset { get; } = asset ?? throw new ArgumentNullException();

        internal ITimeZoneDefinitionResolver Definitions { get; } =
            definitions ?? throw new ArgumentNullException();
    }
}
