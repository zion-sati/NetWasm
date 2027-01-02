// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Hosting.Build.Digests;

internal static class RememberedFileDigestsFactory
{
    // What reads the digests of one build's files, and what notes them for the next. `notes` gives the file of the notes, and null
    // or nothing for a build that notes none.
    public static (IFileDigestReader Reader, IFileDigestKeeper Keeper) Create(Func<string?> notes)
    {
        var (build, stamps) = (new BuildFileDigests(new FileDigestNotesReader(notes)), new FileStampReader());
        return (new RememberingFileDigestReader(new FileDigestReader(), stamps, build, TimeProvider.System),
            new FileDigestKeeper(build, stamps, new FileDigestNotesWriter(notes)));
    }
}
