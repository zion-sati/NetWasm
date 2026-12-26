// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IHostFileListWriter
{
    /// <summary>Writes the JavaScript that declares <paramref name="name"/> as the files a generated host reads.</summary>
    string Write(string name, IEnumerable<PageHostFile> files);
}
