// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Hosting.Build.Digests;

// What a build notes of the files it read, by full path, for the next one.
internal sealed record FileDigestNotes(int Format, IReadOnlyDictionary<string, RememberedDigest> Files)
{
    public const int CurrentFormat = 1;
}
