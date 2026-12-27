// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.IO;
using System.Linq;

namespace NetWasm.FastEdits.HandOvers;

internal sealed class EditFolderCleaner : IEditFolderCleaner
{
    public void Clean(string folder, string? but)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        foreach (var edit in Directory.GetDirectories(folder).Where(path => Path.GetFileName(path) is var name && name != but && EditFolderName.Is(name)))
            Directory.Delete(edit, recursive: true);
    }
}
