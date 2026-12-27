// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Hosting.Build.Digests;

internal interface IFileDigestNotesReader
{
    // The digests earlier builds noted; none where their file is missing, damaged or of another format; null in a build that
    // notes none.
    IReadOnlyDictionary<string, RememberedDigest>? Read();
}
