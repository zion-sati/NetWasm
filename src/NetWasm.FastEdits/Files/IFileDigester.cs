// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Files;

internal interface IFileDigester
{
    /// <summary>The SHA-256 of the content in hexadecimal digits, or null if the file cannot be read.</summary>
    string? Digest(string path);
}
