// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IHostFileJsonWriter
{
    /// <summary>Writes a generated host's files as the JSON a hot-reload build's page reads each time it opens the program.</summary>
    string Write(IEnumerable<PageHostFile> files);
}
