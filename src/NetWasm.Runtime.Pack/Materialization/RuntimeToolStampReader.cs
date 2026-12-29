// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace NetWasm.Runtime.Pack.Materialization;

// A file's size and write time identify it, as in the wasm-tools cache: hashing the tools would cost part of what the
// cache saves. This assembly writes part of the module itself, so its own build counts too.
internal sealed class RuntimeToolStampReader : IRuntimeToolStampReader
{
    public string Read(IEnumerable<string> toolPaths)
    {
        ArgumentNullException.ThrowIfNull(toolPaths);
        var stamps = new StringBuilder(typeof(RuntimeToolStampReader).Module.ModuleVersionId.ToString("N"));
        foreach (var path in toolPaths)
        {
            var file = string.IsNullOrWhiteSpace(path) ? null : FileAt(path);
            stamps.Append(';').Append(file is { Exists: true }
                ? string.Create(CultureInfo.InvariantCulture, $"{file.Length}:{file.LastWriteTimeUtc.Ticks}")
                : "none");
        }
        return stamps.ToString();
    }

    // A link has a size and a time of its own, which stay when it leads to another version of the tool.
    private static FileInfo FileAt(string path)
    {
        var file = new FileInfo(path);
        return file.LinkTarget is null ? file : file.ResolveLinkTarget(returnFinalTarget: true) as FileInfo ?? file;
    }
}
