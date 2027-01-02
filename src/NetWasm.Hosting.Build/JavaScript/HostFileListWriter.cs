// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

internal sealed class HostFileListWriter : IHostFileListWriter
{
    public string Write(string name, IEnumerable<PageHostFile> files)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(files);
        var source = new StringBuilder();
        source.Append("const ").Append(name).AppendLine(" = Object.freeze([");
        foreach (var file in files)
        {
            source.Append("  Object.freeze({ name: ").Append(BrowserHostSource.Json(file.Name))
                .Append(", kind: ").Append(BrowserHostSource.Json(file.Kind))
                .Append(", sha256: ").Append(BrowserHostSource.Json(file.Sha256)).AppendLine(" }),");
        }
        return source.AppendLine("]);").ToString();
    }
}
