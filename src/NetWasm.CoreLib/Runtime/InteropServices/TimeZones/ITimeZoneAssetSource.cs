// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    using System.Diagnostics.CodeAnalysis;

    internal interface ITimeZoneAssetSource
    {
        // Where the asset is, as a lookup's diagnostics name it.
        string Path { get; }

        // The asset's zones, or false with the reason: a FileNotFoundException when the program has no asset, or a
        // PlatformNotSupportedException (TimeZoneAssetValidationException for bad data) when it cannot be read.
        bool TryOpen(
            [NotNullWhen(true)] out TimeZoneAssetZones? zones,
            [NotNullWhen(false)] out Exception? failure);
    }
}
