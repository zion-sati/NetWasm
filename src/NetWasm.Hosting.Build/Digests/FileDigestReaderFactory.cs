// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Hosting.Build.Digests;

internal static class FileDigestReaderFactory
{
    // `notes` gives the file where a build notes digests for the next one, and null or nothing for a build that notes none.
    public static RememberingFileDigestReader Create(Func<string?> notes) => new(
        new FileDigestReader(), new FileStampReader(), new FileDigestNotesReader(notes), new FileDigestNotesWriter(notes), TimeProvider.System);
}
