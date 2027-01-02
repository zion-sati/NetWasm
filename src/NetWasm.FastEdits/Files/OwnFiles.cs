// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.FastEdits.Files;

internal static class OwnFiles
{
    // Windows has no modes. What tells whose file it is there is not written yet, so there are no fast edits.
    public static IOwnFileReader Reader() => OperatingSystem.IsWindows() ? new NoOwnFileReader() : new UnixOwnFileReader();
}
