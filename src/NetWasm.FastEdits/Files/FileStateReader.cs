// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;

namespace NetWasm.FastEdits.Files;

internal sealed class FileStateReader : IFileStateReader
{
    public FileState? Read(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        FileSystemInfo file = new FileInfo(path);
        // A link keeps its own time when the file behind it is written.
        if (file.LinkTarget is not null) file = file.ResolveLinkTarget(returnFinalTarget: true)!;
        return file is FileInfo { Exists: true } found ? new(found.Length, found.LastWriteTimeUtc) : null;
    }
}
