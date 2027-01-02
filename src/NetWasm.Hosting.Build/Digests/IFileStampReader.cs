// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.Digests;

internal interface IFileStampReader
{
    // Null for a file that is gone or cannot be looked at.
    FileStamp? Read(string path);
}
