// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

namespace System.Runtime.InteropServices.TimeZones
{
    using System.Diagnostics.CodeAnalysis;
    using System.IO;
    using System.Runtime.InteropServices.Sidecars;

    // A program without WASI has no sidecars, so no time zone asset: every zone but UTC's is missing.
    internal sealed class UnavailableTimeZoneAssetSource : ITimeZoneAssetSource
    {
        public string Path => SidecarDescriptor.MountPath;

        public bool TryOpen(
            [NotNullWhen(true)] out TimeZoneAssetZones? zones,
            [NotNullWhen(false)] out Exception? failure)
        {
            zones = null;
            failure = new FileNotFoundException(SR.Format(SR.IO_FileNotFound_FileName, Path), Path);
            return false;
        }
    }
}
