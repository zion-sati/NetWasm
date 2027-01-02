// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.Digests;

public interface IFileDigestReader
{
    // The SHA-256 of a file, in lower-case hexadecimal.
    string Read(string path);
}
